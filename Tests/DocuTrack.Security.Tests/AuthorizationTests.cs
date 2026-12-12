using System.Security.Claims;
using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Configuration;
using DocuTrack.Backend.Middleware;
using DocuTrack.Backend.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DocuTrack.Security.Tests;

public sealed class AuthorizationTests
{
    [Fact]
    public async Task BackendRegistersAllFiveNamedRolePolicies()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "DocuTrack.Tests",
                ["Jwt:Audience"] = "DocuTrack.TestClient",
                ["Jwt:SigningKey"] = Convert.ToHexString(
                    System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
                ["Jwt:AccessTokenLifetimeMinutes"] = "15"
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddBackendFoundation(configuration, new TestHostEnvironment("Testing"));
        using var provider = services.BuildServiceProvider();
        var policyProvider = provider.GetRequiredService<IAuthorizationPolicyProvider>();

        var policies = new Dictionary<string, string>
        {
            [AuthorizationPolicyNames.SuperAdmin] = RoleNames.SuperAdmin,
            [AuthorizationPolicyNames.DepartmentAdmin] = RoleNames.DepartmentAdmin,
            [AuthorizationPolicyNames.DepartmentUser] = RoleNames.DepartmentUser,
            [AuthorizationPolicyNames.Approver] = RoleNames.Approver,
            [AuthorizationPolicyNames.RecordsManager] = RoleNames.RecordsManager
        };

        foreach (var (policyName, expectedRole) in policies)
        {
            var policy = await policyProvider.GetPolicyAsync(policyName);
            Assert.NotNull(policy);
            Assert.Contains(policy.Requirements, requirement =>
                requirement is UserRoleRequirement roleRequirement &&
                roleRequirement.RoleName == expectedRole);
        }
    }

    [Theory]
    [InlineData(RoleNames.DepartmentAdmin)]
    [InlineData(RoleNames.DepartmentUser)]
    [InlineData(RoleNames.Approver)]
    [InlineData(RoleNames.RecordsManager)]
    public async Task DepartmentPoliciesRequireMatchingScopedRole(string roleName)
    {
        var user = CreateUser(21, 6, (roleName, RoleScopes.Department, 6));

        Assert.True(await AuthorizeRoleAsync(user, roleName));
        Assert.False(await AuthorizeRoleAsync(user, RoleNames.SuperAdmin));

        var otherDepartmentUser = CreateUser(22, 7, (roleName, RoleScopes.Department, 6));
        Assert.False(await AuthorizeRoleAsync(otherDepartmentUser, roleName));
    }

    [Fact]
    public async Task SuperAdminPolicyDoesNotGrantDepartmentRoles()
    {
        var superAdmin = CreateUser(1, null, (RoleNames.SuperAdmin, RoleScopes.System, null));

        Assert.True(await AuthorizeRoleAsync(superAdmin, RoleNames.SuperAdmin));
        Assert.False(await AuthorizeRoleAsync(superAdmin, RoleNames.DepartmentAdmin));
        Assert.False(await AuthorizeRoleAsync(superAdmin, RoleNames.DepartmentUser));
        Assert.False(await AuthorizeRoleAsync(superAdmin, RoleNames.Approver));
        Assert.False(await AuthorizeRoleAsync(superAdmin, RoleNames.RecordsManager));
    }

    [Fact]
    public async Task DepartmentGuardsAllowOwnDepartmentAndRejectCrossDepartmentAccess()
    {
        var audit = new FakeActivityAuditStore();
        var guards = new AuthorizationGuards(audit);
        var departmentUser = CreateUser(10, 4, (RoleNames.DepartmentUser, RoleScopes.Department, 4));

        await guards.EnsureDepartmentReadAccessAsync(departmentUser, 4, "test resource");
        await guards.EnsureDepartmentOperationalAccessAsync(
            departmentUser,
            4,
            "test resource",
            allowedDepartmentRoles: [RoleNames.DepartmentUser]);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            guards.EnsureDepartmentReadAccessAsync(departmentUser, 5, "test resource"));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            guards.EnsureDepartmentOperationalAccessAsync(
                departmentUser,
                5,
                "test resource",
                allowedDepartmentRoles: [RoleNames.DepartmentUser]));
        Assert.Contains(audit.Entries, entry => entry.ActivityType == ActivityTypes.AccessDenied);
    }

    [Fact]
    public async Task DepartmentAdminCannotAssignSuperAdminAndOtherRolesCannotAssignRoles()
    {
        var audit = new FakeActivityAuditStore();
        var guard = new AuthorizationGuards(audit);
        var departmentAdmin = CreateUser(3, 10, (RoleNames.DepartmentAdmin, RoleScopes.Department, 10));
        var superAdminRole = new Role
        {
            RoleId = 1,
            RoleName = RoleNames.SuperAdmin,
            RoleScope = RoleScopes.System
        };
        var systemUser = new User { UserId = 90, DepartmentId = null };

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            guard.EnsureCanAssignRoleAsync(departmentAdmin, systemUser, superAdminRole, null));

        var departmentUser = CreateUser(4, 10, (RoleNames.DepartmentUser, RoleScopes.Department, 10));
        var ordinaryTarget = new User { UserId = 91, DepartmentId = 10 };
        var ordinaryRole = new Role
        {
            RoleId = 3,
            RoleName = RoleNames.DepartmentUser,
            RoleScope = RoleScopes.Department
        };
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            guard.EnsureCanAssignRoleAsync(departmentUser, ordinaryTarget, ordinaryRole, 10));
    }

    [Fact]
    public async Task ApprovalIsLimitedToAssignedApproverAndProhibitsSelfApproval()
    {
        var guard = new AuthorizationGuards(new FakeActivityAuditStore());
        var approver = CreateUser(17, 8, (RoleNames.Approver, RoleScopes.Department, 8));
        var request = new ApprovalRequest
        {
            RequestId = 23,
            AssignedApprover = 18,
            SubmittedBy = 19,
            Document = new Document { DepartmentId = 8, CreatedBy = 20 },
            Version = new DocumentVersion { UploadedBy = 21 }
        };

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            guard.EnsureAssignedApproverAsync(approver, request));

        request.AssignedApprover = approver.UserId;
        await guard.EnsureAssignedApproverAsync(approver, request);
        await guard.EnsureNotSelfApprovalAsync(approver, request);

        request.SubmittedBy = approver.UserId;
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            guard.EnsureNotSelfApprovalAsync(approver, request));
    }

    [Fact]
    public async Task RecordsManagerCanManageOnlyApprovedRecordsInOwnDepartment()
    {
        var guard = new AuthorizationGuards(new FakeActivityAuditStore());
        var manager = CreateUser(7, 3, (RoleNames.RecordsManager, RoleScopes.Department, 3));
        var approvedRecord = new Document
        {
            DocumentId = 50,
            DepartmentId = 3,
            Status = DocumentStatuses.Approved
        };

        await guard.EnsureCanManageRecordAsync(manager, approvedRecord);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            guard.EnsureCanManageRecordAsync(
                manager,
                new Document { DocumentId = 51, DepartmentId = 3, Status = DocumentStatuses.Draft }));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            guard.EnsureCanManageRecordAsync(
                manager,
                new Document { DocumentId = 52, DepartmentId = 4, Status = DocumentStatuses.Approved }));
    }

    private static async Task<bool> AuthorizeRoleAsync(CurrentUserContext user, string roleName)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Items[CurrentUserContextMiddleware.ContextItemKey] = user;
        var handler = new UserRoleAuthorizationHandler(new HttpContextAccessor { HttpContext = httpContext });
        var requirement = new UserRoleRequirement(roleName);
        var context = new AuthorizationHandlerContext(
            [requirement],
            new ClaimsPrincipal(new ClaimsIdentity("Bearer")),
            null);

        await handler.HandleAsync(context);
        return context.HasSucceeded;
    }

    private static CurrentUserContext CreateUser(
        int userId,
        int? departmentId,
        params (string RoleName, string Scope, int? AssignmentDepartmentId)[] roles)
    {
        return new CurrentUserContext
        {
            UserId = userId,
            DepartmentId = departmentId,
            AccountStatus = AccountStatuses.Active,
            Roles = roles.Select((role, index) => new RoleAssignmentSnapshot(
                index + 1,
                role.RoleName,
                role.Scope,
                role.AssignmentDepartmentId)).ToArray()
        };
    }
}
