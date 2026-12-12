using DocuTrack.Domain.Entities;

namespace DocuTrack.Domain.Interfaces;

public sealed record GeneratedJwtToken(string AccessToken, DateTime ExpiresAtUtc);

/// <summary>
/// Generates signed JWT access tokens for authenticated DocuTrack users.
/// </summary>
public interface IJwtTokenService
{
    GeneratedJwtToken GenerateAccessToken(User user);
    bool IsCredentialStampValid(User user, string credentialStamp);
}
