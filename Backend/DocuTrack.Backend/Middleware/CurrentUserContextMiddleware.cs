using System.Globalization;
using DocuTrack.Application.Services;
using DocuTrack.Domain.Exceptions;

namespace DocuTrack.Backend.Middleware;

public sealed class CurrentUserContextMiddleware
{
    public static readonly object ContextItemKey = new();
    public static readonly object TokenContextItemKey = new();

    private readonly RequestDelegate _next;

    public CurrentUserContextMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IAuthService authService)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var subject = context.User.FindFirst("sub")?.Value;
            if (!int.TryParse(subject, NumberStyles.None, CultureInfo.InvariantCulture, out var userId) ||
                userId <= 0)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            var tokenId = context.User.FindFirst("jti")?.Value;
            var credentialStamp = context.User.FindFirst("credential_stamp")?.Value;
            if (string.IsNullOrWhiteSpace(tokenId) || string.IsNullOrWhiteSpace(credentialStamp))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            try
            {
                context.Items[ContextItemKey] = await authService.GetCurrentUserAsync(
                    userId,
                    tokenId,
                    credentialStamp,
                    context.RequestAborted);
                context.Items[TokenContextItemKey] = new AuthenticatedTokenContext(tokenId);
            }
            catch (AuthenticationFailedException)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            catch (AccountAccessBlockedException)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
        }

        await _next(context);
    }

    public sealed record AuthenticatedTokenContext(string TokenId);
}
