using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Interfaces;
using DocuTrack.Application.Security;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace DocuTrack.Security.Tests;

internal sealed class FakeUserAuthStore : IUserAuthStore
{
    public List<User> Users { get; } = [];
    public List<Role> Roles { get; } = [];
    public bool HasSuperAdmin { get; set; }
    public int AnySuperAdminCallCount { get; private set; }
    public int CreateSuperAdminCallCount { get; private set; }
    public int GetPrimarySuperAdminCallCount { get; private set; }
    public int UpdatePasswordHashCallCount { get; private set; }

    public Task<User?> GetByEmailWithAccessAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Users.SingleOrDefault(user =>
            string.Equals(user.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<User?> GetByIdWithAccessAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Users.SingleOrDefault(user => user.UserId == userId));
    }

    public Task<bool> AnySuperAdminExistsAsync(CancellationToken cancellationToken = default)
    {
        AnySuperAdminCallCount++;
        return Task.FromResult(HasSuperAdmin || Users.Any(user =>
            user.RoleAssignments.Any(assignment =>
                string.Equals(assignment.Role.RoleName, "Super Admin", StringComparison.OrdinalIgnoreCase))));
    }

    public Task<User?> GetPrimarySuperAdminAsync(CancellationToken cancellationToken = default)
    {
        GetPrimarySuperAdminCallCount++;
        return Task.FromResult(Users.FirstOrDefault(user =>
            user.RoleAssignments.Any(assignment =>
                string.Equals(assignment.Role.RoleName, "Super Admin", StringComparison.OrdinalIgnoreCase))));
    }

    public Task<Role?> GetRoleByNameAsync(
        string roleName,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Roles.SingleOrDefault(role =>
            string.Equals(role.RoleName, roleName, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<User> CreateSuperAdminAsync(
        string fullName,
        string normalizedEmail,
        string passwordHash,
        int superAdminRoleId,
        CancellationToken cancellationToken = default)
    {
        CreateSuperAdminCallCount++;
        var role = Roles.Single(item => item.RoleId == superAdminRoleId);
        var user = new User
        {
            UserId = Users.Count + 1,
            FullName = fullName,
            Email = normalizedEmail,
            PasswordHash = passwordHash,
            AccountStatus = "Active",
            DepartmentId = null,
            ScopeDepartmentKey = 0,
            RoleAssignments =
            [
                new UserRoleAssignment
                {
                    UserId = Users.Count + 1,
                    RoleId = role.RoleId,
                    Role = role,
                    DepartmentId = null,
                    ScopeDepartmentKey = 0,
                    AssignmentScope = "System",
                    AssignedBy = null
                }
            ]
        };
        Users.Add(user);
        return Task.FromResult(user);
    }

    public Task UpdatePasswordHashAsync(
        int userId,
        string newPasswordHash,
        CancellationToken cancellationToken = default)
    {
        UpdatePasswordHashCallCount++;
        var user = Users.Single(item => item.UserId == userId);
        user.PasswordHash = newPasswordHash;
        return Task.CompletedTask;
    }
}

internal sealed class FakeActivityAuditStore : IActivityAuditStore
{
    public List<(int? UserId, string ActivityType, string? Details)> Entries { get; } = [];
    public List<(int UserId, string TokenId)> RevokedTokens { get; } = [];

    public Task WriteAsync(
        int? userId,
        string activityType,
        string? activityDetails,
        CancellationToken cancellationToken = default)
    {
        Entries.Add((userId, activityType, activityDetails));
        return Task.CompletedTask;
    }

    public Task RevokeTokenAsync(
        int userId,
        string tokenId,
        CancellationToken cancellationToken = default)
    {
        RevokedTokens.Add((userId, tokenId));
        Entries.Add((userId, DocuTrack.Domain.Constants.ActivityTypes.TokenRevoked, tokenId));
        return Task.CompletedTask;
    }

    public Task<bool> IsTokenRevokedAsync(
        int userId,
        string tokenId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(RevokedTokens.Contains((userId, tokenId)));

}

internal sealed class FakeLoginAttemptTracker : DocuTrack.Application.Security.ILoginAttemptTracker
{
    public bool IsBlocked { get; set; }
    public int RetryAfterSeconds { get; set; } = 60;
    public int FailureCount { get; private set; }
    public int SuccessCount { get; private set; }
    public string? LastNormalizedEmail { get; private set; }
    public string? LastClientIp { get; private set; }
    public int? LastUserId { get; private set; }
    public List<int?> FailureUserIds { get; } = [];

    public Task<LoginAttemptReservation> BeginAttemptAsync(
        string normalizedEmail,
        string? clientIp,
        CancellationToken cancellationToken = default)
    {
        LastNormalizedEmail = normalizedEmail;
        LastClientIp = clientIp;
        return Task.FromResult(new LoginAttemptReservation(
            IsBlocked ? null : Guid.NewGuid(),
            IsBlocked,
            IsBlocked ? RetryAfterSeconds : 0));
    }

    public Task RecordFailureAsync(
        LoginAttemptReservation reservation,
        int? userId,
        CancellationToken cancellationToken = default)
    {
        FailureCount++;
        LastUserId = userId;
        FailureUserIds.Add(userId);
        return Task.CompletedTask;
    }

    public Task RecordSuccessAsync(
        LoginAttemptReservation reservation,
        int userId,
        CancellationToken cancellationToken = default)
    {
        SuccessCount++;
        LastUserId = userId;
        return Task.CompletedTask;
    }
}

internal sealed class FakeJwtTokenService : IJwtTokenService
{
    public GeneratedJwtToken GenerateAccessToken(User user) =>
        new("test-access-token", DateTime.UtcNow.AddMinutes(15));

    public bool IsCredentialStampValid(User user, string credentialStamp) =>
        credentialStamp == "valid-stamp";
}

internal sealed class RecordingPasswordHasher : IPasswordHashingService
{
    public int HashCallCount { get; private set; }

    public string HashPassword(User user, string plaintextPassword)
    {
        HashCallCount++;
        return "recorded-hash";
    }

    public PasswordCheckResult VerifyPassword(User user, string storedHash, string providedPassword) =>
        PasswordCheckResult.Failed;
}

internal sealed class ManualTimeProvider : TimeProvider
{
    public ManualTimeProvider(DateTimeOffset utcNow)
    {
        UtcNow = utcNow;
    }

    public DateTimeOffset UtcNow { get; private set; }

    public override DateTimeOffset GetUtcNow() => UtcNow;

    public void Advance(TimeSpan duration) => UtcNow = UtcNow.Add(duration);
}

internal sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
{
    public string EnvironmentName { get; set; } = environmentName;
    public string ApplicationName { get; set; } = "DocuTrack.Security.Tests";
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

internal sealed class FakeDatabaseConnectivityChecker(
    DocuTrack.Infrastructure.Persistence.DatabaseConnectivityStatus status)
    : DocuTrack.Infrastructure.Persistence.IDatabaseConnectivityChecker
{
    public Task<DocuTrack.Infrastructure.Persistence.DatabaseConnectivityStatus> CheckAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(status);
}
