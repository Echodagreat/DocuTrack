using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

public sealed class DashboardStore : IDashboardStore
{
    private readonly DocuTrackDbContext _dbContext;

    public DashboardStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<DashboardCounts> GetCountsAsync(
        int? departmentId,
        int actorUserId,
        CancellationToken cancellationToken = default,
        bool includeDepartmentAdminStats = true,
        bool includeAllDepartmentDocuments = true)
    {
        var departments = _dbContext.Departments.AsNoTracking();
        var users = _dbContext.Users.AsNoTracking();
        var documents = _dbContext.Documents.AsNoTracking();
        var approvals = _dbContext.ApprovalRequests.AsNoTracking();
        var archives = _dbContext.ArchiveRecords.AsNoTracking();

        if (departmentId is int scopedDepartmentId)
        {
            departments = departments.Where(
                department => department.DepartmentId == scopedDepartmentId);
            users = users.Where(user => user.DepartmentId == scopedDepartmentId);
            documents = documents.Where(document => document.DepartmentId == scopedDepartmentId);
            approvals = approvals.Where(
                request => request.Document.DepartmentId == scopedDepartmentId);
            archives = archives.Where(
                record => record.Document.DepartmentId == scopedDepartmentId);

            if (!includeAllDepartmentDocuments)
            {
                documents = ApplyVisibleDocumentScope(documents, actorUserId);
                approvals = approvals.Where(request =>
                    request.Document.CreatedBy == actorUserId ||
                    request.Document.VisibilityScope == DocumentVisibilities.Department ||
                    request.AssignedApprover == actorUserId);
                archives = archives.Where(record =>
                    record.Document.CreatedBy == actorUserId ||
                    record.Document.VisibilityScope == DocumentVisibilities.Department ||
                    record.Document.ApprovalRequests.Any(request => request.AssignedApprover == actorUserId));
            }
        }

        var totalDepartments = includeDepartmentAdminStats
            ? await departments.CountAsync(cancellationToken)
            : 0;
        var activeDepartments = includeDepartmentAdminStats
            ? await departments.CountAsync(
                department => department.DepartmentStatus == DepartmentStatuses.Active,
                cancellationToken)
            : 0;
        var totalUsers = includeDepartmentAdminStats
            ? await users.CountAsync(cancellationToken)
            : 0;
        var activeUsers = includeDepartmentAdminStats
            ? await users.CountAsync(
                user => user.AccountStatus == AccountStatuses.Active,
                cancellationToken)
            : 0;
        var totalDocuments = await documents.CountAsync(cancellationToken);
        var pendingApprovals = await approvals.CountAsync(
            request => request.ApprovalStatus == ApprovalRequestStatuses.Pending ||
                request.ApprovalStatus == ApprovalRequestStatuses.Queued,
            cancellationToken);
        var archivedRecords = await archives.CountAsync(cancellationToken);

        var myDocuments = await documents.CountAsync(
            document => document.CreatedBy == actorUserId,
            cancellationToken);
        var myPendingApprovals = await approvals.CountAsync(
            request => request.AssignedApprover == actorUserId &&
                request.ApprovalStatus == ApprovalRequestStatuses.Pending,
            cancellationToken);

        var documentsByStatus = await documents
            .GroupBy(document => document.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(
                item => item.Status,
                item => item.Count,
                cancellationToken);

        var documentsByCategory = await documents
            .GroupBy(document => document.Category.CategoryName)
            .Select(group => new { Category = group.Key, Count = group.Count() })
            .OrderByDescending(item => item.Count)
            .Take(8)
            .ToDictionaryAsync(
                item => item.Category,
                item => item.Count,
                cancellationToken);

        var fromMonth = new DateTime(
            DateTime.UtcNow.Year,
            DateTime.UtcNow.Month,
            1,
            0,
            0,
            0,
            DateTimeKind.Utc).AddMonths(-5);

        var monthly = await documents
            .Where(document => document.CreatedAt >= fromMonth)
            .GroupBy(document => new { document.CreatedAt.Year, document.CreatedAt.Month })
            .Select(group => new
            {
                group.Key.Year,
                group.Key.Month,
                Count = group.Count()
            })
            .ToListAsync(cancellationToken);

        var monthlyDocuments = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var offset = 0; offset < 6; offset++)
        {
            var month = fromMonth.AddMonths(offset);
            var key = month.ToString("yyyy-MM");
            monthlyDocuments[key] = monthly
                .Where(item => item.Year == month.Year && item.Month == month.Month)
                .Select(item => item.Count)
                .FirstOrDefault();
        }

        return new DashboardCounts(
            totalDepartments,
            activeDepartments,
            totalUsers,
            activeUsers,
            totalDocuments,
            pendingApprovals,
            archivedRecords,
            myDocuments,
            myPendingApprovals,
            documentsByStatus,
            documentsByCategory,
            monthlyDocuments);
    }

    private static IQueryable<DocuTrack.Domain.Entities.Document> ApplyVisibleDocumentScope(
        IQueryable<DocuTrack.Domain.Entities.Document> documents,
        int actorUserId) => documents.Where(document =>
            document.CreatedBy == actorUserId ||
            document.VisibilityScope == DocumentVisibilities.Department ||
            document.ApprovalRequests.Any(request => request.AssignedApprover == actorUserId));
}
