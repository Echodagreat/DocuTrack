using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace DocuTrack.Infrastructure.Security;

public sealed class PasswordHashingService : IPasswordHashingService
{
    public const int IterationCount = 600_000;

    private readonly PasswordHasher<User> _passwordHasher;

    public PasswordHashingService(IOptions<PasswordHasherOptions> options)
    {
        _passwordHasher = new PasswordHasher<User>(options);
    }

    public string HashPassword(User user, string plaintextPassword)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentException.ThrowIfNullOrEmpty(plaintextPassword);
        return _passwordHasher.HashPassword(user, plaintextPassword);
    }

    public PasswordCheckResult VerifyPassword(User user, string storedHash, string providedPassword)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (string.IsNullOrEmpty(storedHash) || string.IsNullOrEmpty(providedPassword))
        {
            return PasswordCheckResult.Failed;
        }

        PasswordVerificationResult result;
        try
        {
            result = _passwordHasher.VerifyHashedPassword(user, storedHash, providedPassword);
        }
        catch (FormatException)
        {
            return PasswordCheckResult.Failed;
        }

        return result switch
        {
            PasswordVerificationResult.Success => PasswordCheckResult.Success,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordCheckResult.SuccessRehashNeeded,
            _ => PasswordCheckResult.Failed
        };
    }
}
