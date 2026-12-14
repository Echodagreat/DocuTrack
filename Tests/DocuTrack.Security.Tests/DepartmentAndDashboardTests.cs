using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Security.Tests;

public sealed class DepartmentAndDashboardTests
{
    [Fact]
    public async Task CreateDepartmentPersistsNormalizedValuesAndAudits()
    {
        await using var dbContext = CreateContext();
        var audit = new FakeActivityAuditStore();
        var service = new DepartmentService(new DepartmentStore(dbContext), audit);

        var created = await service.CreateAsync(42, "  Finance  ", "  Budget records  ");

        Assert.True(created.DepartmentId > 0);
        Assert.Equal("Finance", created.DepartmentName);
        Assert.Equal("Budget records", created.Description);
        Assert.Equal(DepartmentStatuses.Active, created.DepartmentStatus);
        Assert.Equal(0, created.UserCount);

        var listed = await service.ListAsync(null, null);
        var single = Assert.Single(listed);
        Assert.Equal("Finance", single.DepartmentName);

        var auditEntry = Assert.Single(audit.Entries);
        Assert.Equal(42, auditEntry.UserId);
        Assert.Equal(ActivityTypes.DepartmentCreated, auditEntry.ActivityType);
        Assert.Contains("Finance", auditEntry.Details);
    }

    [Fact]
    public async Task CreateDepartmentRejectsDuplicateNameIgnoringCase()
    {
        await using var dbContext = CreateContext();
        var service = new DepartmentService(new DepartmentStore(dbContext), new FakeActivityAuditStore());

        await service.CreateAsync(1, "Finance", null);

        await Assert.ThrowsAsync<DomainValidationException>(
            () => service.CreateAsync(1, "  finance ", null));
    }

    [Fact]
    public async Task UpdateAndStatusChangeArePersistedAndAudited()
    {
        await using var dbContext = CreateContext();
        var audit = new FakeActivityAuditStore();
        var service = new DepartmentService(new DepartmentStore(dbContext), audit);

        var created = await service.CreateAsync(7, "Operations", null);
        var updated = await service.UpdateAsync(7, created.DepartmentId, "Operations West", "Regional");

        Assert.Equal("Operations West", updated.DepartmentName);
        Assert.Equal("Regional", updated.Description);

        var deactivated = await service.SetStatusAsync(7, created.DepartmentId, "inactive");
        Assert.Equal(DepartmentStatuses.Inactive, deactivated.DepartmentStatus);

        Assert.Contains(audit.Entries, entry => entry.ActivityType == ActivityTypes.DepartmentUpdated);
        Assert.Contains(audit.Entries, entry => entry.ActivityType == ActivityTypes.DepartmentStatusChanged);

        var reloaded = await service.GetAsync(created.DepartmentId);
        Assert.Equal(DepartmentStatuses.Inactive, reloaded.DepartmentStatus);
    }

    [Fact]
    public async Task DepartmentStatusMustBeActiveOrInactive()
    {
        await using var dbContext = CreateContext();
        var service = new DepartmentService(new DepartmentStore(dbContext), new FakeActivityAuditStore());
        var created = await service.CreateAsync(1, "Legal", null);

        await Assert.ThrowsAsync<DomainValidationException>(
            () => service.SetStatusAsync(1, created.DepartmentId, "Archived"));

        Assert.Throws<DomainValidationException>(
            () => service.ListAsync(null, "Retired").GetAwaiter().GetResult());
    }

    [Fact]
    public async Task UnknownDepartmentThrowsNotFoundForLookups()
    {
        await using var dbContext = CreateContext();
        var service = new DepartmentService(new DepartmentStore(dbContext), new FakeActivityAuditStore());

        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.GetAsync(999));
    }

    [Fact]
    public async Task DashboardStoreReturnsSystemWideAndDepartmentScopedCounts()
    {
        await using var dbContext = await SeedDashboardDataAsync();
        var store = new DashboardStore(dbContext);

        var system = await store.GetCountsAsync(null, 1);
        Assert.Equal(3, system.TotalDepartments);
        Assert.Equal(2, system.ActiveDepartments);
        Assert.Equal(3, system.TotalUsers);
        Assert.Equal(2, system.ActiveUsers);
        Assert.Equal(2, system.TotalDocuments);
        Assert.Equal(1, system.PendingApprovals);
        Assert.Equal(1, system.ArchivedRecords);
        Assert.Equal(1, system.DocumentsByStatus[DocumentStatuses.Draft]);
        Assert.Equal(1, system.DocumentsByStatus[DocumentStatuses.Approved]);

        var department = await store.GetCountsAsync(1, 1);
        Assert.Equal(1, department.TotalDepartments);
        Assert.Equal(1, department.ActiveDepartments);
        Assert.Equal(2, department.TotalUsers);
        Assert.Equal(1, department.ActiveUsers);
        Assert.Equal(1, department.TotalDocuments);
        Assert.Equal(1, department.PendingApprovals);
        Assert.Equal(1, department.ArchivedRecords);
    }

    [Fact]
    public async Task DashboardServiceScopesDepartmentUsersToTheirOwnDepartment()
    {
        await using var dbContext = await SeedDashboardDataAsync();
        var service = new DashboardService(new DashboardStore(dbContext));

        var superAdmin = new CurrentUserContext
        {
            UserId = 90,
            FullName = "System Admin",
            Email = "admin@example.test",
            DepartmentId = null,
            AccountStatus = AccountStatuses.Active,
            Roles =
            [
                new RoleAssignmentSnapshot(1, RoleNames.SuperAdmin, RoleScopes.System, null)
            ]
        };

        var systemSummary = await service.GetSummaryAsync(superAdmin);
        Assert.True(systemSummary.IsSystemWide);
        Assert.Null(systemSummary.DepartmentId);
        Assert.Equal(3, systemSummary.TotalDepartments);
        Assert.Equal(3, systemSummary.TotalUsers);

        var departmentUser = new CurrentUserContext
        {
            UserId = 11,
            FullName = "Alpha User",
            Email = "alpha@example.test",
            DepartmentId = 1,
            DepartmentName = "Alpha",
            AccountStatus = AccountStatuses.Active,
            Roles =
            [
                new RoleAssignmentSnapshot(3, RoleNames.DepartmentUser, RoleScopes.Department, 1)
            ]
        };

        var departmentSummary = await service.GetSummaryAsync(departmentUser);
        Assert.False(departmentSummary.IsSystemWide);
        Assert.Equal(1, departmentSummary.DepartmentId);
        Assert.Equal("Alpha", departmentSummary.DepartmentName);
        Assert.Equal(0, departmentSummary.TotalDepartments);
        Assert.Equal(0, departmentSummary.TotalUsers);
        Assert.Equal(1, departmentSummary.TotalDocuments);
    }

    [Fact]
    public async Task EmployeeDashboardCountsOnlyDocumentsVisibleToThatEmployee()
    {
        await using var dbContext = await SeedDashboardDataAsync();
        dbContext.Documents.AddRange(
            new Document
            {
                DocumentId = 33,
                DepartmentId = 1,
                CategoryId = 21,
                CreatedBy = 12,
                Title = "Another employee private record",
                ReferenceNo = "ALP-PRIVATE",
                Status = DocumentStatuses.Draft,
                VisibilityScope = DocumentVisibilities.Private,
                DocumentDate = new DateOnly(2026, 1, 12)
            },
            new Document
            {
                DocumentId = 34,
                DepartmentId = 1,
                CategoryId = 21,
                CreatedBy = 12,
                Title = "Department shared record",
                ReferenceNo = "ALP-SHARED",
                Status = DocumentStatuses.Approved,
                VisibilityScope = DocumentVisibilities.Department,
                DocumentDate = new DateOnly(2026, 1, 13)
            });
        await dbContext.SaveChangesAsync();

        var actor = new CurrentUserContext
        {
            UserId = 11,
            DepartmentId = 1,
            DepartmentName = "Alpha",
            AccountStatus = AccountStatuses.Active,
            Roles =
            [
                new RoleAssignmentSnapshot(3, RoleNames.DepartmentUser, RoleScopes.Department, 1)
            ]
        };

        var summary = await new DashboardService(new DashboardStore(dbContext)).GetSummaryAsync(actor);

        Assert.Equal(2, summary.TotalDocuments);
        Assert.Equal(1, summary.MyDocuments);
        Assert.Equal(0, summary.TotalUsers);
        Assert.Equal(0, summary.TotalDepartments);
        Assert.Contains(DocumentStatuses.Draft, summary.DocumentsByStatus.Keys);
        Assert.Contains(DocumentStatuses.Approved, summary.DocumentsByStatus.Keys);
    }

    [Fact]
    public async Task DashboardServiceRejectsAccountsWithoutDepartmentOrSystemRole()
    {
        await using var dbContext = await SeedDashboardDataAsync();
        var service = new DashboardService(new DashboardStore(dbContext));

        var unassigned = new CurrentUserContext
        {
            UserId = 99,
            AccountStatus = AccountStatuses.Active,
            DepartmentId = null,
            Roles = []
        };

        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => service.GetSummaryAsync(unassigned));
    }

    private static DocuTrackDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<DocuTrackDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new DocuTrackDbContext(options);
    }

    private static async Task<DocuTrackDbContext> SeedDashboardDataAsync()
    {
        var dbContext = CreateContext();

        dbContext.Departments.AddRange(
            new Department
            {
                DepartmentId = 1,
                DepartmentName = "Alpha",
                DepartmentStatus = DepartmentStatuses.Active
            },
            new Department
            {
                DepartmentId = 2,
                DepartmentName = "Beta",
                DepartmentStatus = DepartmentStatuses.Active
            },
            new Department
            {
                DepartmentId = 3,
                DepartmentName = "Gamma",
                DepartmentStatus = DepartmentStatuses.Inactive
            });

        dbContext.Users.AddRange(
            new User
            {
                UserId = 11,
                DepartmentId = 1,
                ScopeDepartmentKey = 1,
                FullName = "Alpha Active",
                Email = "alpha.active@example.test",
                PasswordHash = "hash",
                AccountStatus = AccountStatuses.Active
            },
            new User
            {
                UserId = 12,
                DepartmentId = 1,
                ScopeDepartmentKey = 1,
                FullName = "Alpha Inactive",
                Email = "alpha.inactive@example.test",
                PasswordHash = "hash",
                AccountStatus = AccountStatuses.Inactive
            },
            new User
            {
                UserId = 13,
                DepartmentId = 2,
                ScopeDepartmentKey = 2,
                FullName = "Beta Active",
                Email = "beta.active@example.test",
                PasswordHash = "hash",
                AccountStatus = AccountStatuses.Active
            });

        dbContext.Categories.AddRange(
            new Category
            {
                CategoryId = 21,
                DepartmentId = 1,
                CategoryName = "Alpha Category",
                CreatedBy = 11
            },
            new Category
            {
                CategoryId = 22,
                DepartmentId = 2,
                CategoryName = "Beta Category",
                CreatedBy = 13
            });

        dbContext.Documents.AddRange(
            new Document
            {
                DocumentId = 31,
                DepartmentId = 1,
                CategoryId = 21,
                CreatedBy = 11,
                Title = "Alpha Draft",
                ReferenceNo = "ALP-001",
                Status = DocumentStatuses.Draft,
                DocumentDate = new DateOnly(2026, 1, 10),
                CreatedAt = new DateTime(2026, 1, 10, 8, 0, 0, DateTimeKind.Utc),
                UpdatedAt = new DateTime(2026, 1, 10, 8, 0, 0, DateTimeKind.Utc)
            },
            new Document
            {
                DocumentId = 32,
                DepartmentId = 2,
                CategoryId = 22,
                CreatedBy = 13,
                Title = "Beta Approved",
                ReferenceNo = "BET-001",
                Status = DocumentStatuses.Approved,
                DocumentDate = new DateOnly(2026, 1, 11),
                CreatedAt = new DateTime(2026, 1, 11, 8, 0, 0, DateTimeKind.Utc),
                UpdatedAt = new DateTime(2026, 1, 11, 8, 0, 0, DateTimeKind.Utc)
            });

        dbContext.ApprovalRequests.AddRange(
            new ApprovalRequest
            {
                RequestId = 41,
                DocumentId = 31,
                VersionId = 1,
                SubmittedBy = 11,
                AssignedApprover = 11,
                SubmissionDate = new DateTime(2026, 1, 12, 8, 0, 0, DateTimeKind.Utc),
                ApprovalStatus = ApprovalRequestStatuses.Pending,
                WorkflowMode = ApprovalWorkflowModes.ParallelAny
            },
            new ApprovalRequest
            {
                RequestId = 42,
                DocumentId = 32,
                VersionId = 2,
                SubmittedBy = 13,
                AssignedApprover = 13,
                SubmissionDate = new DateTime(2026, 1, 12, 9, 0, 0, DateTimeKind.Utc),
                ApprovalStatus = ApprovalRequestStatuses.Approved,
                WorkflowMode = ApprovalWorkflowModes.ParallelAny
            });

        dbContext.ArchiveRecords.Add(new ArchiveRecord
        {
            ArchiveId = 61,
            DocumentId = 31,
            VersionId = 1,
            ArchivedBy = 11,
            ArchiveDate = new DateTime(2026, 1, 20, 8, 0, 0, DateTimeKind.Utc),
            ArchiveReason = "Retention period"
        });

        await dbContext.SaveChangesAsync();
        return dbContext;
    }
}
