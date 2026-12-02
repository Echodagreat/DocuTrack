using DocuTrack.Domain.Entities;

namespace DocuTrack.Domain.Interfaces;

/// <summary>
/// Result of verifying a candidate plaintext password against a stored password hash.
/// </summary>
public enum PasswordCheckResult
{
    Failed = 0,
    Success = 1,
    SuccessRehashNeeded = 2
}

/// <summary>
/// Abstraction for secure password hashing and constant-time verification.
/// </summary>
public interface IPasswordHashingService
{
    string HashPassword(User user, string plaintextPassword);
    PasswordCheckResult VerifyPassword(User user, string storedHash, string providedPassword);
}
