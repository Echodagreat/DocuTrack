namespace DocuTrack.Domain.Exceptions;

/// <summary>
/// Thrown when email/password authentication fails.
/// </summary>
public sealed class AuthenticationFailedException : Exception
{
    public AuthenticationFailedException(string message = "Invalid email or password.")
        : base(message)
    {
    }
}

/// <summary>
/// Thrown when an account or its assigned department is inactive or locked.
/// </summary>
public sealed class AccountAccessBlockedException : Exception
{
    public string ErrorCode { get; }

    public AccountAccessBlockedException(string errorCode, string message)
        : base(message)
    {
        ErrorCode = errorCode;
    }
}

/// <summary>
/// Thrown when repeated failed login attempts trigger brute-force throttling.
/// </summary>
public sealed class RateLimitExceededException : Exception
{
    public int RetryAfterSeconds { get; }

    public RateLimitExceededException(int retryAfterSeconds, string message)
        : base(message)
    {
        RetryAfterSeconds = retryAfterSeconds;
    }
}

/// <summary>
/// Thrown when an authenticated user lacks role, scope, department, or ownership permission.
/// </summary>
public sealed class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException(string message = "You are not authorized to perform this operation.")
        : base(message)
    {
    }
}

/// <summary>
/// Thrown when a domain business rule or validation invariant is violated.
/// </summary>
public sealed class DomainValidationException : Exception
{
    public DomainValidationException(string message)
        : base(message)
    {
    }
}
