using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Shared.Models;
using DocuTrack.Shared.Models.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> Login(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _authService.LoginAsync(
            request.Email,
            request.Password,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        return Ok(new LoginResponse
        {
            AccessToken = result.AccessToken,
            ExpiresAtUtc = result.ExpiresAtUtc,
            User = ToDto(result.User)
        });
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(AuthenticatedUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<AuthenticatedUserDto> GetCurrentUser()
    {
        return Ok(ToDto(GetCurrentUserContext()));
    }

    [Authorize]
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var user = GetCurrentUserContext();
        var token = GetAuthenticatedTokenContext();
        await _authService.LogoutAsync(user.UserId, token.TokenId, cancellationToken);
        return NoContent();
    }

    [Authorize]
    [HttpPost("change-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword(
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var user = GetCurrentUserContext();
        await _authService.ChangePasswordAsync(
            user.UserId,
            request.CurrentPassword,
            request.NewPassword,
            cancellationToken);
        return NoContent();
    }

    private CurrentUserContext GetCurrentUserContext()
    {
        if (HttpContext.Items.TryGetValue(CurrentUserContextMiddleware.ContextItemKey, out var value) &&
            value is CurrentUserContext user)
        {
            return user;
        }

        throw new AuthenticationFailedException();
    }

    private CurrentUserContextMiddleware.AuthenticatedTokenContext GetAuthenticatedTokenContext()
    {
        if (HttpContext.Items.TryGetValue(CurrentUserContextMiddleware.TokenContextItemKey, out var value) &&
            value is CurrentUserContextMiddleware.AuthenticatedTokenContext token)
        {
            return token;
        }

        throw new AuthenticationFailedException();
    }

    private static AuthenticatedUserDto ToDto(CurrentUserContext user)
    {
        return new AuthenticatedUserDto
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Email = user.Email,
            DepartmentId = user.DepartmentId,
            DepartmentName = user.DepartmentName,
            AccountStatus = user.AccountStatus,
            MustChangePassword = user.MustChangePassword,
            Roles = user.Roles
                .Select(role => new UserRoleClaimDto
                {
                    RoleId = role.RoleId,
                    RoleName = role.RoleName,
                    RoleScope = role.RoleScope,
                    DepartmentId = role.DepartmentId
                })
                .ToArray()
        };
    }
}
