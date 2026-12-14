using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Security.Tests;

public sealed class UserAndCategoryAdministrationTests
{
    private const string StrongPassword = "Str0ng!Password1";

    [Fact]
    public async Task SuperAdminCreatesDepartmentUserWithScopedRoleAndAudit()
    {
        await using var dbContext = await SeedAsync();
        var audit = new FakeActivityAuditStore();
        var service = CreateUserService(dbContext, audit);

        var created = await service.CreateAsync(
            SuperAdminActor,
            new CreateUserCommand("  New Alpha User ", "  New.Alpha@Example.Test ", 1, new[] { 3 }, StrongPassword));

        Assert.Equal("New Alpha User", created.FullName);
        Assert.Equal("new.alpha@example.test", created.Email);
        Assert.Equal(1, created.DepartmentId);
        Assert.Equal("Alpha", created.DepartmentName);
        Assert.Equal(AccountStatuses.Active, created.AccountStatus);
        Assert.Equal(RoleNames.DepartmentUser, Assert.Single(created.Roles).RoleName);

        dbContext.ChangeTracker.Clear();
        var stored = await dbContext.Users
            .Include(user => user.RoleAssignments)
            .SingleAsync(user => user.UserId == created.UserId);

        Assert.Equal(1, stored.ScopeDepartmentKey);
        var assignment = Assert.Single(stored.RoleAssignments);
        Assert.Equal(1, assignment.DepartmentId);
        Assert.Equal(1, assignment.ScopeDepartmentKey);
        Assert.Equal(RoleScopes.Department, assignment.AssignmentScope);

        var auditEntry = Assert.Single(audit.Entries);
        Assert.Equal(ActivityTypes.UserCreated, auditEntry.ActivityType);
        Assert.Contains("new.alpha@example.test", auditEntry.Details);
    }

    [Fact]
    public async Task DepartmentAdminCanCreateOnlyInOwnDepartment()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateUserService(dbContext, new FakeActivityAuditStore());

        var created = await service.CreateAsync(
            AlphaAdminActor,
            new CreateUserCommand("Alpha Colleague", "alpha.colleague@example.test", 1, new[] { 3 }, StrongPassword));

        Assert.Equal(1, created.DepartmentId);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.CreateAsync(
            AlphaAdminActor,
            new CreateUserCommand("Beta Colleague", "beta.colleague@example.test", 2, new[] { 3 }, StrongPassword)));
    }

    [Fact]
    public async Task DepartmentAdminCannotAssignRolesOutsideOwnDepartment()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateUserService(dbContext, new FakeActivityAuditStore());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.CreateAsync(
            AlphaAdminActor,
            new CreateUserCommand("Cross Dept", "cross.dept@example.test", 2, new[] { 3 }, StrongPassword)));
    }

    [Fact]
    public async Task DepartmentUsersCannotHoldSystemScopedRolesAndSuperAdminCannotBeCombined()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateUserService(dbContext, new FakeActivityAuditStore());

        await Assert.ThrowsAsync<DomainValidationException>(() => service.CreateAsync(
            SuperAdminActor,
            new CreateUserCommand("Illegal Dept", "illegal.dept@example.test", 1, new[] { 1 }, StrongPassword)));

        await Assert.ThrowsAsync<DomainValidationException>(() => service.CreateAsync(
            SuperAdminActor,
            new CreateUserCommand("Mixed System", "mixed.system@example.test", null, new[] { 1, 3 }, StrongPassword)));
    }

    [Fact]
    public async Task SuperAdminAccountMustBeSystemScoped()
    {
        await using var dbContext = await SeedAsync();
        var audit = new FakeActivityAuditStore();
        var service = CreateUserService(dbContext, audit);

        var created = await service.CreateAsync(
            SuperAdminActor,
            new CreateUserCommand("Second Admin", "second.admin@example.test", null, new[] { 1 }, StrongPassword));

        Assert.Null(created.DepartmentId);
        Assert.Equal(RoleNames.SuperAdmin, Assert.Single(created.Roles).RoleName);

        dbContext.ChangeTracker.Clear();
        var stored = await dbContext.Users
            .Include(user => user.RoleAssignments)
            .SingleAsync(user => user.UserId == created.UserId);

        Assert.Equal(DepartmentScopeKeys.System, stored.ScopeDepartmentKey);
        var assignment = Assert.Single(stored.RoleAssignments);
        Assert.Null(assignment.DepartmentId);
        Assert.Equal(DepartmentScopeKeys.System, assignment.ScopeDepartmentKey);
        Assert.Equal(RoleScopes.System, assignment.AssignmentScope);
    }

    [Fact]
    public async Task DuplicateEmailIsRejectedIgnoringCase()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateUserService(dbContext, new FakeActivityAuditStore());

        await Assert.ThrowsAsync<DomainValidationException>(() => service.CreateAsync(
            SuperAdminActor,
            new CreateUserCommand("Duplicate", "  ALPHA.USER@example.test ", 1, new[] { 3 }, StrongPassword)));
    }

    [Fact]
    public async Task UpdatingDepartmentIsRejectedBecauseTransfersAreNotApproved()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateUserService(dbContext, new FakeActivityAuditStore());

        await Assert.ThrowsAsync<DomainValidationException>(() => service.UpdateAsync(
            SuperAdminActor,
            102,
            new UpdateUserCommand("Alpha User Renamed", "alpha.user@example.test", 2, new[] { 3 })));

        dbContext.ChangeTracker.Clear();
        var stored = await dbContext.Users.SingleAsync(user => user.UserId == 102);
        Assert.Equal(1, stored.DepartmentId);
        Assert.Equal(1, stored.ScopeDepartmentKey);
    }

    [Fact]
    public async Task UpdatingProfileAndRolesWithinDepartmentIsPersistedAndAudited()
    {
        await using var dbContext = await SeedAsync();
        var audit = new FakeActivityAuditStore();
        var service = CreateUserService(dbContext, audit);

        var updated = await service.UpdateAsync(
            AlphaAdminActor,
            102,
            new UpdateUserCommand("Alpha User Renamed", "alpha.renamed@example.test", 1, new[] { 2, 3 }));

        Assert.Equal("Alpha User Renamed", updated.FullName);
        Assert.Equal("alpha.renamed@example.test", updated.Email);
        Assert.Equal(2, updated.Roles.Count);

        dbContext.ChangeTracker.Clear();
        var stored = await dbContext.Users
            .Include(user => user.RoleAssignments)
            .SingleAsync(user => user.UserId == 102);

        Assert.Equal(1, stored.ScopeDepartmentKey);
        Assert.Equal(2, stored.RoleAssignments.Count);
        Assert.All(stored.RoleAssignments, assignment =>
        {
            Assert.Equal(1, assignment.DepartmentId);
            Assert.Equal(1, assignment.ScopeDepartmentKey);
            Assert.Equal(RoleScopes.Department, assignment.AssignmentScope);
        });

        Assert.Contains(audit.Entries, entry => entry.ActivityType == ActivityTypes.UserUpdated);
    }

    [Fact]
    public async Task DepartmentAdminCannotEditOrDeactivateAnotherDepartmentsUser()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateUserService(dbContext, new FakeActivityAuditStore());

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => service.UpdateAsync(
            AlphaAdminActor,
            104,
            new UpdateUserCommand("Beta User", "beta.user@example.test", 2, new[] { 3 })));

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => service.ChangeStatusAsync(AlphaAdminActor, 104, AccountStatuses.Inactive));
    }

    [Fact]
    public async Task UsersCannotDeactivateTheirOwnAccount()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateUserService(dbContext, new FakeActivityAuditStore());

        await Assert.ThrowsAsync<DomainValidationException>(
            () => service.ChangeStatusAsync(AlphaAdminActor, 101, AccountStatuses.Inactive));
    }

    [Fact]
    public async Task DeactivatingAndResettingPasswordArePersistedAndAudited()
    {
        await using var dbContext = await SeedAsync();
        var audit = new FakeActivityAuditStore();
        var service = CreateUserService(dbContext, audit);

        var deactivated = await service.ChangeStatusAsync(AlphaAdminActor, 102, "inactive");
        Assert.Equal(AccountStatuses.Inactive, deactivated.AccountStatus);

        await service.ResetPasswordAsync(AlphaAdminActor, 102, StrongPassword);

        Assert.Contains(audit.Entries, entry => entry.ActivityType == ActivityTypes.UserStatusChanged);
        Assert.Contains(audit.Entries, entry => entry.ActivityType == ActivityTypes.UserPasswordReset);
    }

    [Fact]
    public async Task ActiveSuperAdminCountIgnoresInactiveAndDepartmentRoles()
    {
        await using var dbContext = await SeedAsync();
        var store = new UserStore(dbContext);

        Assert.Equal(1, await store.CountActiveSuperAdminsAsync(null));
        Assert.Equal(0, await store.CountActiveSuperAdminsAsync(100));
    }

    [Fact]
    public async Task DepartmentAdminOnlySeesOwnDepartmentAndCannotAssignSystemRoles()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateUserService(dbContext, new FakeActivityAuditStore());

        var visible = await service.ListAsync(AlphaAdminActor, null, null, null);
        Assert.All(visible, user => Assert.Equal(1, user.DepartmentId));
        Assert.Contains(visible, user => user.UserId == 102);

        var assignableRoles = await service.ListAssignableRolesAsync(AlphaAdminActor);
        Assert.All(assignableRoles, role => Assert.Equal(RoleScopes.Department, role.RoleScope));

        var departments = await service.ListAssignableDepartmentsAsync(AlphaAdminActor);
        var onlyDepartment = Assert.Single(departments);
        Assert.Equal(1, onlyDepartment.DepartmentId);
    }

    [Fact]
    public async Task SuperAdminSeesAllUsersAndSystemRole()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateUserService(dbContext, new FakeActivityAuditStore());

        var visible = await service.ListAsync(SuperAdminActor, null, null, null);
        Assert.Contains(visible, user => user.UserId == 101);
        Assert.Contains(visible, user => user.UserId == 104);

        var assignableRoles = await service.ListAssignableRolesAsync(SuperAdminActor);
        Assert.Contains(assignableRoles, role => role.RoleName == RoleNames.SuperAdmin);
    }

    [Fact]
    public async Task DepartmentAdminManagesCategoriesOnlyInOwnDepartment()
    {
        await using var dbContext = await SeedAsync();
        var audit = new FakeActivityAuditStore();
        var service = CreateCategoryService(dbContext, audit);

        var created = await service.CreateAsync(AlphaAdminActor, "  Contracts ", 1, "  Signed agreements ");

        Assert.Equal(1, created.DepartmentId);
        Assert.Equal("Contracts", created.CategoryName);
        Assert.Equal("Signed agreements", created.Description);
        Assert.Equal("Alpha Admin", created.CreatedByName);

        Assert.Contains(audit.Entries, entry => entry.ActivityType == ActivityTypes.CategoryCreated);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => service.CreateAsync(AlphaAdminActor, "Beta Category", 2, null));
    }

    [Fact]
    public async Task SuperAdminCanReadAllCategoriesButCannotMutateThem()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateCategoryService(dbContext, new FakeActivityAuditStore());

        var all = await service.ListAsync(SuperAdminActor, null, null);
        Assert.Contains(all, category => category.DepartmentId == 1);
        Assert.Contains(all, category => category.DepartmentId == 2);

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => service.CreateAsync(SuperAdminActor, "Governance Category", 1, null));
        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => service.UpdateAsync(SuperAdminActor, 201, "Governance Category", null));
        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => service.DeleteAsync(SuperAdminActor, 201));
    }

    [Fact]
    public async Task CategoryReadsAreScopedForDepartmentUsers()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateCategoryService(dbContext, new FakeActivityAuditStore());

        var own = await service.ListAsync(AlphaUserActor, null, null);
        Assert.All(own, category => Assert.Equal(1, category.DepartmentId));

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => service.ListAsync(AlphaUserActor, null, 2));
        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => service.GetAsync(AlphaUserActor, 202));
    }

    [Fact]
    public async Task CategoryNamesMustBeUniquePerDepartmentButMayRepeatAcrossDepartments()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateCategoryService(dbContext, new FakeActivityAuditStore());

        await Assert.ThrowsAsync<DomainValidationException>(
            () => service.CreateAsync(AlphaAdminActor, "  policies ", 1, null));

        var beta = await service.CreateAsync(BetaAdminActor, "Policies", 2, null);
        Assert.Equal(2, beta.DepartmentId);
    }

    [Fact]
    public async Task CategoryWithDocumentsCannotBeDeletedButAnUnusedCategoryCan()
    {
        await using var dbContext = await SeedAsync();
        var audit = new FakeActivityAuditStore();
        var service = CreateCategoryService(dbContext, audit);

        await Assert.ThrowsAsync<DomainValidationException>(
            () => service.DeleteAsync(AlphaAdminActor, 201));

        await service.DeleteAsync(AlphaAdminActor, 203);

        dbContext.ChangeTracker.Clear();
        Assert.False(await dbContext.Categories.AnyAsync(category => category.CategoryId == 203));
        Assert.Contains(audit.Entries, entry => entry.ActivityType == ActivityTypes.CategoryDeleted);
    }

    [Fact]
    public async Task CategoryCannotBeCreatedInAnInactiveDepartment()
    {
        await using var dbContext = await SeedAsync();
        var service = CreateCategoryService(dbContext, new FakeActivityAuditStore());

        // Department 3 is inactive but the Super Admin cannot mutate anyway; use a
        // department rename to exercise the inactive check through an allowed actor.
        dbContext.ChangeTracker.Clear();
        var gamma = await dbContext.Departments.SingleAsync(department => department.DepartmentId == 3);
        gamma.DepartmentStatus = DepartmentStatuses.Inactive;
        await dbContext.SaveChangesAsync();

        var gammaAdmin = new CurrentUserContext
        {
            UserId = 105,
            FullName = "Gamma Admin",
            Email = "gamma.admin@example.test",
            DepartmentId = 3,
            DepartmentName = "Gamma",
            AccountStatus = AccountStatuses.Active,
            Roles = [new RoleAssignmentSnapshot(2, RoleNames.DepartmentAdmin, RoleScopes.Department, 3)]
        };

        await Assert.ThrowsAsync<DomainValidationException>(
            () => service.CreateAsync(gammaAdmin, "Inactive Category", 3, null));
    }

    private static IUserService CreateUserService(DocuTrackDbContext dbContext, FakeActivityAuditStore audit)
    {
        var guards = new AuthorizationGuards(audit);
        return new UserService(
            new UserStore(dbContext),
            audit,
            new RecordingPasswordHasher(),
            guards,
            guards);
    }

    private static ICategoryService CreateCategoryService(DocuTrackDbContext dbContext, FakeActivityAuditStore audit)
    {
        var guards = new AuthorizationGuards(audit);
        return new CategoryService(new CategoryStore(dbContext), audit, guards);
    }

    private static CurrentUserContext SuperAdminActor => new()
    {
        UserId = 100,
        FullName = "System Admin",
        Email = "super.admin@example.test",
        DepartmentId = null,
        AccountStatus = AccountStatuses.Active,
        Roles = [new RoleAssignmentSnapshot(1, RoleNames.SuperAdmin, RoleScopes.System, null)]
    };

    private static CurrentUserContext AlphaAdminActor => new()
    {
        UserId = 101,
        FullName = "Alpha Admin",
        Email = "alpha.admin@example.test",
        DepartmentId = 1,
        DepartmentName = "Alpha",
        AccountStatus = AccountStatuses.Active,
        Roles = [new RoleAssignmentSnapshot(2, RoleNames.DepartmentAdmin, RoleScopes.Department, 1)]
    };

    private static CurrentUserContext AlphaUserActor => new()
    {
        UserId = 102,
        FullName = "Alpha User",
        Email = "alpha.user@example.test",
        DepartmentId = 1,
        DepartmentName = "Alpha",
        AccountStatus = AccountStatuses.Active,
        Roles = [new RoleAssignmentSnapshot(3, RoleNames.DepartmentUser, RoleScopes.Department, 1)]
    };

    private static CurrentUserContext BetaAdminActor => new()
    {
        UserId = 103,
        FullName = "Beta Admin",
        Email = "beta.admin@example.test",
        DepartmentId = 2,
        DepartmentName = "Beta",
        AccountStatus = AccountStatuses.Active,
        Roles = [new RoleAssignmentSnapshot(2, RoleNames.DepartmentAdmin, RoleScopes.Department, 2)]
    };

    private static async Task<DocuTrackDbContext> SeedAsync()
    {
        var options = new DbContextOptionsBuilder<DocuTrackDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var dbContext = new DocuTrackDbContext(options);

        var superAdminRole = new Role
        {
            RoleId = 1,
            RoleName = RoleNames.SuperAdmin,
            RoleScope = RoleScopes.System,
            Description = "System governance"
        };
        var departmentAdminRole = new Role
        {
            RoleId = 2,
            RoleName = RoleNames.DepartmentAdmin,
            RoleScope = RoleScopes.Department,
            Description = "Department administration"
        };
        var departmentUserRole = new Role
        {
            RoleId = 3,
            RoleName = RoleNames.DepartmentUser,
            RoleScope = RoleScopes.Department,
            Description = "Department contributor"
        };

        dbContext.Roles.AddRange(superAdminRole, departmentAdminRole, departmentUserRole);

        dbContext.Departments.AddRange(
            new Department { DepartmentId = 1, DepartmentName = "Alpha", DepartmentStatus = DepartmentStatuses.Active },
            new Department { DepartmentId = 2, DepartmentName = "Beta", DepartmentStatus = DepartmentStatuses.Active },
            new Department { DepartmentId = 3, DepartmentName = "Gamma", DepartmentStatus = DepartmentStatuses.Active });

        dbContext.Users.AddRange(
            new User
            {
                UserId = 100,
                DepartmentId = null,
                ScopeDepartmentKey = DepartmentScopeKeys.System,
                FullName = "System Admin",
                Email = "super.admin@example.test",
                PasswordHash = "hash",
                AccountStatus = AccountStatuses.Active,
                RoleAssignments =
                [
                    new UserRoleAssignment
                    {
                        RoleId = 1,
                        Role = superAdminRole,
                        DepartmentId = null,
                        ScopeDepartmentKey = DepartmentScopeKeys.System,
                        AssignmentScope = RoleScopes.System,
                        AssignedAt = DateTime.UtcNow
                    }
                ]
            },
            new User
            {
                UserId = 101,
                DepartmentId = 1,
                ScopeDepartmentKey = 1,
                FullName = "Alpha Admin",
                Email = "alpha.admin@example.test",
                PasswordHash = "hash",
                AccountStatus = AccountStatuses.Active,
                RoleAssignments =
                [
                    new UserRoleAssignment
                    {
                        RoleId = 2,
                        Role = departmentAdminRole,
                        DepartmentId = 1,
                        ScopeDepartmentKey = 1,
                        AssignmentScope = RoleScopes.Department,
                        AssignedAt = DateTime.UtcNow
                    }
                ]
            },
            new User
            {
                UserId = 102,
                DepartmentId = 1,
                ScopeDepartmentKey = 1,
                FullName = "Alpha User",
                Email = "alpha.user@example.test",
                PasswordHash = "hash",
                AccountStatus = AccountStatuses.Active,
                RoleAssignments =
                [
                    new UserRoleAssignment
                    {
                        RoleId = 3,
                        Role = departmentUserRole,
                        DepartmentId = 1,
                        ScopeDepartmentKey = 1,
                        AssignmentScope = RoleScopes.Department,
                        AssignedAt = DateTime.UtcNow
                    }
                ]
            },
            new User
            {
                UserId = 103,
                DepartmentId = 2,
                ScopeDepartmentKey = 2,
                FullName = "Beta Admin",
                Email = "beta.admin@example.test",
                PasswordHash = "hash",
                AccountStatus = AccountStatuses.Active,
                RoleAssignments =
                [
                    new UserRoleAssignment
                    {
                        RoleId = 2,
                        Role = departmentAdminRole,
                        DepartmentId = 2,
                        ScopeDepartmentKey = 2,
                        AssignmentScope = RoleScopes.Department,
                        AssignedAt = DateTime.UtcNow
                    }
                ]
            },
            new User
            {
                UserId = 104,
                DepartmentId = 2,
                ScopeDepartmentKey = 2,
                FullName = "Beta User",
                Email = "beta.user@example.test",
                PasswordHash = "hash",
                AccountStatus = AccountStatuses.Active,
                RoleAssignments =
                [
                    new UserRoleAssignment
                    {
                        RoleId = 3,
                        Role = departmentUserRole,
                        DepartmentId = 2,
                        ScopeDepartmentKey = 2,
                        AssignmentScope = RoleScopes.Department,
                        AssignedAt = DateTime.UtcNow
                    }
                ]
            });

        dbContext.Categories.AddRange(
            new Category
            {
                CategoryId = 201,
                DepartmentId = 1,
                CategoryName = "Policies",
                Description = "Alpha policies",
                CreatedBy = 101
            },
            new Category
            {
                CategoryId = 202,
                DepartmentId = 2,
                CategoryName = "Guidelines",
                Description = "Beta guidelines",
                CreatedBy = 103
            },
            new Category
            {
                CategoryId = 203,
                DepartmentId = 1,
                CategoryName = "Unused",
                Description = null,
                CreatedBy = 101
            });

        dbContext.Documents.Add(new Document
        {
            DocumentId = 301,
            DepartmentId = 1,
            CategoryId = 201,
            CreatedBy = 102,
            Title = "Alpha Policy",
            ReferenceNo = "ALP-201",
            Status = DocumentStatuses.Draft,
            DocumentDate = new DateOnly(2026, 1, 10),
            CreatedAt = new DateTime(2026, 1, 10, 8, 0, 0, DateTimeKind.Utc),
            UpdatedAt = new DateTime(2026, 1, 10, 8, 0, 0, DateTimeKind.Utc)
        });

        await dbContext.SaveChangesAsync();
        return dbContext;
    }
}
