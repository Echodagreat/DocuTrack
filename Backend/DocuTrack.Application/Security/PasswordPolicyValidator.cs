using DocuTrack.Domain.Exceptions;

namespace DocuTrack.Application.Security;

/// <summary>
/// Enforces minimum password complexity requirements across account bootstrap and password changes.
/// </summary>
public static class PasswordPolicyValidator
{
    public const int MinLength = 12;
    public const int MaxLength = 255;

    public static void ValidateOrThrow(string password, string contextLabel = "Password")
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new DomainValidationException($"{contextLabel} is required.");
        }

        if (password.Length < MinLength || password.Length > MaxLength)
        {
            throw new DomainValidationException(
                $"{contextLabel} must be between {MinLength} and {MaxLength} characters.");
        }

        var hasUpper = password.Any(char.IsUpper);
        var hasLower = password.Any(char.IsLower);
        var hasDigit = password.Any(char.IsDigit);
        var hasSpecial = password.Any(ch => !char.IsLetterOrDigit(ch));

        if (!hasUpper || !hasLower || !hasDigit || !hasSpecial)
        {
            throw new DomainValidationException(
                $"{contextLabel} must include uppercase, lowercase, numeric, and special characters.");
        }
    }
}
