using DocuTrack.Application.Services;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;
using DocuTrack.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace DocuTrack.Security.Tests;

public sealed class AuthServiceTests
{
    [Fact]
    public async Task ValidLoginReturnsServerLoadedRoleAndDepartmentContext()
    {
        var fixture = CreateFixture(AccountStatuses.Active);

        var result = await fixture.Service.LoginAsync(
            "  STAFF@EXAMPLE.TEST ",
            "Correct!Password2026",
            "192.0.2.12");

        Assert.Equal("test-access-token", result.AccessToken);
        Assert.Equal(17, result.User.UserId);
        Assert.Equal(8, result.User.DepartmentId);
        Assert.Equal("Operations", result.User.DepartmentName);
        Assert.Contains(result.User.Roles, role =>
            role.RoleName == RoleNames.DepartmentUser && role.DepartmentId == 8);
        Assert.Equal(1, fixture.Tracker.SuccessCount);
        Assert.Equal("staff@example.test", fixture.Tracker.LastNormalizedEmail);
        Assert.Contains(fixture.Audit.Entries, entry => entry.ActivityType == ActivityTypes.LoginSucceeded);
    }

    [Fact]
    public async Task BadPasswordAndUnknownEmailHaveTheSameAuthenticationFailure()
    {
        var fixture = CreateFixture(AccountStatuses.Active);

        var badPassword = await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            fixture.Service.LoginAsync("staff@example.test", "Wrong!Password2026", "192.0.2.12"));
        var unknownEmail = await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            fixture.Service.LoginAsync("unknown@example.test", "Wrong!Password2026", "192.0.2.12"));

        Assert.Equal(badPassword.Message, unknownEmail.Message);
        Assert.Equal(2, fixture.Tracker.FailureCount);
        Assert.Contains(17, fixture.Tracker.FailureUserIds);
        Assert.Contains(null, fixture.Tracker.FailureUserIds);
        Assert.Equal(2, fixture.Audit.Entries.Count(entry => entry.ActivityType == ActivityTypes.LoginFailed));
    }

    [Theory]
    [InlineData(AccountStatuses.Inactive, "AccountInactive")]
    [InlineData(AccountStatuses.Locked, "AccountLocked")]
    public async Task InactiveAndLockedAccountsCannotLogin(
        string accountStatus,
        string expectedErrorCode)
    {
        var fixture = CreateFixture(accountStatus);

        var exception = await Assert.ThrowsAsync<AccountAccessBlockedException>(() =>
            fixture.Service.LoginAsync("staff@example.test", "Correct!Password2026", "192.0.2.12"));

        Assert.Equal(expectedErrorCode, exception.ErrorCode);
        Assert.Equal(1, fixture.Tracker.FailureCount);
        Assert.Equal(0, fixture.Tracker.SuccessCount);
        Assert.DoesNotContain(fixture.Audit.Entries, entry => entry.ActivityType == ActivityTypes.LoginSucceeded);
    }

    [Fact]
    public async Task InactiveDepartmentBlocksAnOtherwiseValidUser()
    {
        var fixture = CreateFixture(AccountStatuses.Active, DepartmentStatuses.Inactive);

        var exception = await Assert.ThrowsAsync<AccountAccessBlockedException>(() =>
            fixture.Service.LoginAsync("staff@example.test", "Correct!Password2026", null));

        Assert.Equal("DepartmentInactive", exception.ErrorCode);
        Assert.Equal(1, fixture.Tracker.FailureCount);
    }

    [Fact]
    public async Task LogoutRevokesTheCurrentToken()
    {
        var fixture = CreateFixture(AccountStatuses.Active);

        await fixture.Service.LogoutAsync(17, "session-jti");

        Assert.Contains((17, "session-jti"), fixture.Audit.RevokedTokens);
        Assert.Contains(fixture.Audit.Entries, entry => entry.ActivityType == ActivityTypes.UserLogout);
    }

    [Fact]
    public async Task CurrentUserRejectsRevokedTokensAndCredentialStampsFromOlderHashes()
    {
        var fixture = CreateFixture(AccountStatuses.Active);
        fixture.Audit.RevokedTokens.Add((17, "revoked-jti"));

        await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            fixture.Service.GetCurrentUserAsync(17, "revoked-jti", "valid-stamp"));
        await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            fixture.Service.GetCurrentUserAsync(17, "older-jti", "invalid-stamp"));

        var context = await fixture.Service.GetCurrentUserAsync(17, "current-jti", "valid-stamp");
        Assert.Equal(17, context.UserId);
    }

    private static AuthFixture CreateFixture(
        string accountStatus,
        string departmentStatus = DepartmentStatuses.Active)
    {
        var hasher = new PasswordHashingService(
            Options.Create(new PasswordHasherOptions { IterationCount = 1_000 }));
        var role = new Role
        {
            RoleId = 3,
            RoleName = RoleNames.DepartmentUser,
            RoleScope = RoleScopes.Department
        };
        var user = new User
        {
            UserId = 17,
            DepartmentId = 8,
            FullName = "Staff Member",
            Email = "staff@example.test",
            AccountStatus = accountStatus,
            Department = new Department
            {
                DepartmentId = 8,
                DepartmentName = "Operations",
                DepartmentStatus = departmentStatus
            },
            RoleAssignments =
            [
                new UserRoleAssignment
                {
                    UserId = 17,
                    RoleId = role.RoleId,
                    DepartmentId = 8,
                    Role = role
                }
            ]
        };
        user.PasswordHash = hasher.HashPassword(user, "Correct!Password2026");

        var store = new FakeUserAuthStore();
        store.Users.Add(user);
        var tracker = new FakeLoginAttemptTracker();
        var audit = new FakeActivityAuditStore();
        var service = new AuthService(
            store,
            hasher,
            new FakeJwtTokenService(),
            tracker,
            audit);

        return new AuthFixture(service, tracker, audit);
    }

    private sealed record AuthFixture(
        AuthService Service,
        FakeLoginAttemptTracker Tracker,
        FakeActivityAuditStore Audit);
}
