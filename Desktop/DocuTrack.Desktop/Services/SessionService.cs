using DocuTrack.Shared.Models.Auth;

namespace DocuTrack.Desktop.Services;

/// <summary>
/// Holds the signed-in user's token and profile for the lifetime of the desktop process.
/// Nothing is written to disk.
/// </summary>
public sealed class SessionService
{
    public string? AccessToken { get; private set; }

    public DateTime ExpiresAtUtc { get; private set; }

    public AuthenticatedUserDto? CurrentUser { get; private set; }

    public bool IsAuthenticated =>
        !string.IsNullOrWhiteSpace(AccessToken) && CurrentUser is not null;

    public void Start(LoginResponse response)
    {
        AccessToken = response.AccessToken;
        ExpiresAtUtc = response.ExpiresAtUtc;
        CurrentUser = response.User;
    }

    public void Clear()
    {
        AccessToken = null;
        ExpiresAtUtc = default;
        CurrentUser = null;
    }
}
