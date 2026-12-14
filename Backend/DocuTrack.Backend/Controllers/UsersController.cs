using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Shared.Models;
using DocuTrack.Shared.Models.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// User administration. The service layer enforces department scope and role
/// assignment rules for every operation; the controller only maps contracts.
/// </summary>
[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController : ControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<UserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> List(
        [FromQuery] string? search,
        [FromQuery] string? role,
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var users = await _userService.ListAsync(actor, search, role, status, cancellationToken);
        return Ok(users.Select(ToDto).ToArray());
    }

    [HttpGet("roles")]
    [ProducesResponseType(typeof(IReadOnlyList<AssignableRoleDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssignableRoleDto>>> ListAssignableRoles(
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var roles = await _userService.ListAssignableRolesAsync(actor, cancellationToken);
        return Ok(roles.Select(role => new AssignableRoleDto
        {
            RoleId = role.RoleId,
            RoleName = role.RoleName,
            RoleScope = role.RoleScope,
            Description = role.Description
        }).ToArray());
    }

    [HttpGet("departments")]
    [ProducesResponseType(typeof(IReadOnlyList<AssignableDepartmentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AssignableDepartmentDto>>> ListAssignableDepartments(
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var departments = await _userService.ListAssignableDepartmentsAsync(actor, cancellationToken);
        return Ok(departments.Select(department => new AssignableDepartmentDto
        {
            DepartmentId = department.DepartmentId,
            DepartmentName = department.DepartmentName,
            DepartmentStatus = department.DepartmentStatus
        }).ToArray());
    }

    [HttpGet("{userId:int}")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> Get(
        int userId,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var user = await _userService.GetAsync(actor, userId, cancellationToken);
        return Ok(ToDto(user));
    }

    [HttpPost]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<UserDto>> Create(
        CreateUserRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var user = await _userService.CreateAsync(
            actor,
            new CreateUserCommand(
                request.FullName,
                request.Email,
                request.DepartmentId,
                request.RoleIds ?? new List<int>(),
                request.InitialPassword),
            cancellationToken);

        return CreatedAtAction(nameof(Get), new { userId = user.UserId }, ToDto(user));
    }

    [HttpPut("{userId:int}")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<UserDto>> Update(
        int userId,
        UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var user = await _userService.UpdateAsync(
            actor,
            userId,
            new UpdateUserCommand(
                request.FullName,
                request.Email,
                request.DepartmentId,
                request.RoleIds ?? new List<int>()),
            cancellationToken);

        return Ok(ToDto(user));
    }

    [HttpPatch("{userId:int}/status")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<UserDto>> ChangeStatus(
        int userId,
        ChangeUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var user = await _userService.ChangeStatusAsync(
            actor,
            userId,
            request.AccountStatus,
            cancellationToken);

        return Ok(ToDto(user));
    }

    [HttpPost("{userId:int}/reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ResetPassword(
        int userId,
        ResetUserPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        await _userService.ResetPasswordAsync(
            actor,
            userId,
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

    private static UserDto ToDto(UserSummary user) => new()
    {
        UserId = user.UserId,
        FullName = user.FullName,
        Email = user.Email,
        DepartmentId = user.DepartmentId,
        DepartmentName = user.DepartmentName,
        AccountStatus = user.AccountStatus,
        MustChangePassword = user.MustChangePassword,
        Roles = user.Roles
            .Select(role => new UserRoleDto
            {
                RoleId = role.RoleId,
                RoleName = role.RoleName,
                RoleScope = role.RoleScope,
                DepartmentId = role.DepartmentId
            })
            .ToArray()
    };
}
