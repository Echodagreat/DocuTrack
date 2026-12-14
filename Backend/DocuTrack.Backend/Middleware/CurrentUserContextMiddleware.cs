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
                var currentUser = await authService.GetCurrentUserAsync(
                    userId,
                    tokenId,
                    credentialStamp,
                    context.RequestAborted);
                context.Items[ContextItemKey] = currentUser;
                context.Items[TokenContextItemKey] = new AuthenticatedTokenContext(tokenId);

                if (currentUser.MustChangePassword &&
                    !IsPasswordChangeAllowedPath(context.Request.Path))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(new
                    {
                        statusCode = StatusCodes.Status403Forbidden,
                        errorCode = "PasswordChangeRequired",
                        message = "You must change your temporary password before using DocuTrack.",
                        traceId = context.TraceIdentifier,
                        timestampUtc = DateTime.UtcNow
                    });
                    return;
                }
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

    private static bool IsPasswordChangeAllowedPath(PathString path)
    {
        return path.StartsWithSegments("/api/auth/me", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWithSegments("/api/auth/change-password", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWithSegments("/api/auth/logout", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase);
    }
}
