using DocuTrack.Application.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Services;

public sealed record AuthLoginResult(
    string AccessToken,
    DateTime ExpiresAtUtc,
    CurrentUserContext User);

public interface IAuthService
{
    Task<AuthLoginResult> LoginAsync(
        string email,
        string password,
        string? clientIp,
        CancellationToken cancellationToken = default);

    Task<CurrentUserContext> GetCurrentUserAsync(
        int userId,
        CancellationToken cancellationToken = default);

    Task LogoutAsync(int userId, CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(
        int userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Implements authentication, account status validation, brute-force protection, and password management.
/// </summary>
public sealed class AuthService : IAuthService
{
    private static readonly User DummyUser = new() { UserId = -1, Email = "dummy@local.invalid" };

    private readonly IUserAuthStore _userAuthStore;
    private readonly IPasswordHashingService _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly ILoginAttemptTracker _attemptTracker;
    private readonly IActivityAuditStore _auditStore;
    private readonly Lazy<string> _dummyHash;

    public AuthService(
        IUserAuthStore userAuthStore,
        IPasswordHashingService passwordHasher,
        IJwtTokenService jwtTokenService,
        ILoginAttemptTracker attemptTracker,
        IActivityAuditStore auditStore)
    {
        _userAuthStore = userAuthStore;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _attemptTracker = attemptTracker;
        _auditStore = auditStore;
        _dummyHash = new Lazy<string>(() =>
            _passwordHasher.HashPassword(DummyUser, Guid.NewGuid().ToString("N")));
    }

    public async Task<AuthLoginResult> LoginAsync(
        string email,
        string password,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            throw new DomainValidationException("Email and password are required.");
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        var (isBlocked, retryAfterSeconds) = _attemptTracker.CheckBlocked(normalizedEmail, clientIp);
        if (isBlocked)
        {
            await _auditStore.WriteAsync(
                null,
                ActivityTypes.LoginRateLimited,
                "Login blocked due to repeated failed attempts.",
                cancellationToken);

            throw new RateLimitExceededException(
                retryAfterSeconds,
                "Too many failed login attempts. Please try again later.");
        }

        var user = await _userAuthStore.GetByEmailWithAccessAsync(normalizedEmail, cancellationToken);
        if (user is null)
        {
            // Spend comparable PBKDF2 verification time to prevent timing-based user enumeration.
            _ = _passwordHasher.VerifyPassword(DummyUser, _dummyHash.Value, password);
            _attemptTracker.RecordFailure(normalizedEmail, clientIp);

            await _auditStore.WriteAsync(
                null,
                ActivityTypes.LoginFailed,
                "Failed login attempt for unknown email.",
                cancellationToken);

            throw new AuthenticationFailedException();
        }

        var passwordResult = _passwordHasher.VerifyPassword(user, user.PasswordHash, password);
        if (passwordResult == PasswordCheckResult.Failed)
        {
            _attemptTracker.RecordFailure(normalizedEmail, clientIp);

            await _auditStore.WriteAsync(
                user.UserId,
                ActivityTypes.LoginFailed,
                "Failed login attempt due to invalid password.",
                cancellationToken);

            throw new AuthenticationFailedException();
        }

        EnsureAccountAndDepartmentActive(user, out var blockedErrorCode, out var blockedMessage);
        if (blockedErrorCode is not null)
        {
            await _auditStore.WriteAsync(
                user.UserId,
                ActivityTypes.LoginFailed,
                $"Login blocked: {blockedErrorCode}.",
                cancellationToken);

            throw new AccountAccessBlockedException(blockedErrorCode, blockedMessage!);
        }

        if (passwordResult == PasswordCheckResult.SuccessRehashNeeded)
        {
            var upgradedHash = _passwordHasher.HashPassword(user, password);
            await _userAuthStore.UpdatePasswordHashAsync(user.UserId, upgradedHash, cancellationToken);
        }

        _attemptTracker.RecordSuccess(normalizedEmail);

        var token = _jwtTokenService.GenerateAccessToken(user);
        await _auditStore.WriteAsync(
            user.UserId,
            ActivityTypes.LoginSucceeded,
            "User authenticated successfully.",
            cancellationToken);

        return new AuthLoginResult(token.AccessToken, token.ExpiresAtUtc, MapContext(user));
    }

    public async Task<CurrentUserContext> GetCurrentUserAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userAuthStore.GetByIdWithAccessAsync(userId, cancellationToken);
        if (user is null)
        {
            throw new AuthenticationFailedException("Authenticated user no longer exists.");
        }

        EnsureAccountAndDepartmentActive(user, out var blockedErrorCode, out var blockedMessage);
        if (blockedErrorCode is not null)
        {
            throw new AccountAccessBlockedException(blockedErrorCode, blockedMessage!);
        }

        return MapContext(user);
    }

    public Task LogoutAsync(int userId, CancellationToken cancellationToken = default)
    {
        return _auditStore.WriteAsync(
            userId,
            ActivityTypes.UserLogout,
            "User logged out.",
            cancellationToken);
    }

    public async Task ChangePasswordAsync(
        int userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(currentPassword))
        {
            throw new DomainValidationException("Current password is required.");
        }

        PasswordPolicyValidator.ValidateOrThrow(newPassword, "New password");

        if (string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
        {
            throw new DomainValidationException("New password must be different from the current password.");
        }

        var user = await _userAuthStore.GetByIdWithAccessAsync(userId, cancellationToken)
            ?? throw new AuthenticationFailedException("User account was not found.");

        EnsureAccountAndDepartmentActive(user, out var blockedErrorCode, out var blockedMessage);
        if (blockedErrorCode is not null)
        {
            throw new AccountAccessBlockedException(blockedErrorCode, blockedMessage!);
        }

        var check = _passwordHasher.VerifyPassword(user, user.PasswordHash, currentPassword);
        if (check == PasswordCheckResult.Failed)
        {
            await _auditStore.WriteAsync(
                user.UserId,
                ActivityTypes.LoginFailed,
                "Password change rejected due to incorrect current password.",
                cancellationToken);
            throw new AuthenticationFailedException("Current password is incorrect.");
        }

        var newHash = _passwordHasher.HashPassword(user, newPassword);
        await _userAuthStore.UpdatePasswordHashAsync(user.UserId, newHash, cancellationToken);

        await _auditStore.WriteAsync(
            user.UserId,
            ActivityTypes.PasswordChanged,
            "User changed account password.",
            cancellationToken);
    }

    public static CurrentUserContext MapContext(User user)
    {
        var roles = user.RoleAssignments
            .Where(a => a.Role is not null)
            .Select(a => new RoleAssignmentSnapshot(
                a.RoleId,
                a.Role.RoleName,
                a.Role.RoleScope,
                a.DepartmentId))
            .ToArray();

        return new CurrentUserContext
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Email = user.Email,
            DepartmentId = user.DepartmentId,
            DepartmentName = user.Department?.DepartmentName,
            AccountStatus = user.AccountStatus,
            Roles = roles
        };
    }

    private static void EnsureAccountAndDepartmentActive(
        User user,
        out string? errorCode,
        out string? message)
    {
        if (string.Equals(user.AccountStatus, AccountStatuses.Inactive, StringComparison.OrdinalIgnoreCase))
        {
            errorCode = "AccountInactive";
            message = "This account is inactive. Contact your administrator.";
            return;
        }

        if (string.Equals(user.AccountStatus, AccountStatuses.Locked, StringComparison.OrdinalIgnoreCase))
        {
            errorCode = "AccountLocked";
            message = "This account is locked. Contact your administrator.";
            return;
        }

        if (!string.Equals(user.AccountStatus, AccountStatuses.Active, StringComparison.OrdinalIgnoreCase))
        {
            errorCode = "AccountUnavailable";
            message = "This account is not active.";
            return;
        }

        if (user.DepartmentId is not null &&
            !string.Equals(user.Department?.DepartmentStatus, DepartmentStatuses.Active, StringComparison.OrdinalIgnoreCase))
        {
            errorCode = "DepartmentInactive";
            message = "Your assigned department is inactive.";
            return;
        }

        errorCode = null;
        message = null;
    }
}
