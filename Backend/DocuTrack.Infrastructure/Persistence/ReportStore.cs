using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

public sealed class ReportStore : IReportStore
{
    private readonly DocuTrackDbContext _dbContext;

    public ReportStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ReportQueryResult> RunAsync(
        ReportFilter filter,
        int? scopedDepartmentId,
        CancellationToken cancellationToken = default)
    {
        return filter.ReportKey switch
        {
            "document-inventory" => await DocumentInventoryAsync(filter, scopedDepartmentId, cancellationToken),
            "documents-by-category" => await DocumentsByCategoryAsync(filter, scopedDepartmentId, cancellationToken),
            "documents-by-department" => await DocumentsByDepartmentAsync(scopedDepartmentId, cancellationToken),
            "pending-approvals" => await PendingApprovalsAsync(scopedDepartmentId, cancellationToken),
            "approval-history" => await ApprovalHistoryAsync(filter, scopedDepartmentId, cancellationToken),
            "archived-documents" => await ArchivedDocumentsAsync(filter, scopedDepartmentId, cancellationToken),
            "user-activity" => await UserActivityAsync(filter, scopedDepartmentId, cancellationToken),
            "department-summary" => await DepartmentSummaryAsync(scopedDepartmentId, cancellationToken),
            _ => throw new ArgumentException($"Unknown report key '{filter.ReportKey}'.")
        };
    }

    private async Task<ReportQueryResult> DocumentInventoryAsync(
        ReportFilter filter,
        int? departmentId,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.Documents
            .AsNoTracking()
            .Include(document => document.Department)
            .Include(document => document.Category)
            .Include(document => document.CreatedByUser)
            .AsQueryable();

        query = ApplyDocumentScope(query, filter, departmentId);

        var rows = await query
            .OrderByDescending(document => document.DocumentDate)
            .ThenBy(document => document.Title)
            .Select(document => new
            {
                document.ReferenceNo,
                document.Title,
                Department = document.Department.DepartmentName,
                Category = document.Category.CategoryName,
                document.Status,
                document.VisibilityScope,
                document.DocumentDate,
                document.CreatedByUser.FullName
            })
            .ToListAsync(cancellationToken);

        var columns = new[]
        {
            new ReportColumn("Reference", 120),
            new ReportColumn("Title", 220),
            new ReportColumn("Department", 130),
            new ReportColumn("Category", 140),
            new ReportColumn("Status", 110),
            new ReportColumn("Visibility", 110),
            new ReportColumn("Document date", 110),
            new ReportColumn("Created by", 150)
        };

        var data = rows.Select(row => (IReadOnlyList<string>)new[]
        {
            row.ReferenceNo,
            row.Title,
            row.Department,
            row.Category,
            row.Status,
            row.VisibilityScope,
            row.DocumentDate.ToString("yyyy-MM-dd"),
            row.FullName
        }).ToArray();

        return new ReportQueryResult(
            columns,
            data,
            new[]
            {
                new KeyValuePair<string, string>("Documents", rows.Count.ToString()),
                new KeyValuePair<string, string>("Approved", rows.Count(row => row.Status == DocumentStatuses.Approved).ToString()),
                new KeyValuePair<string, string>("Pending", rows.Count(row => row.Status == DocumentStatuses.PendingApproval).ToString())
            });
    }

    private async Task<ReportQueryResult> DocumentsByCategoryAsync(
        ReportFilter filter,
        int? departmentId,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.Documents
            .AsNoTracking()
            .Include(document => document.Category)
            .Include(document => document.Department)
            .AsQueryable();

        query = ApplyDocumentScope(query, filter, departmentId);

        var documents = await query
            .Select(document => new
            {
                Category = document.Category.CategoryName,
                Department = document.Department.DepartmentName,
                document.Status
            })
            .ToListAsync(cancellationToken);

        var rows = documents
            .GroupBy(document => new { document.Category, document.Department })
            .Select(group => new
            {
                group.Key.Category,
                group.Key.Department,
                Total = group.Count(),
                Approved = group.Count(document => document.Status == DocumentStatuses.Approved),
                Pending = group.Count(document => document.Status == DocumentStatuses.PendingApproval),
                Archived = group.Count(document => document.Status == DocumentStatuses.Archived)
            })
            .OrderByDescending(row => row.Total)
            .ThenBy(row => row.Category)
            .ToArray();

        return new ReportQueryResult(
            new[]
            {
                new ReportColumn("Category", 190),
                new ReportColumn("Department", 150),
                new ReportColumn("Documents", 100),
                new ReportColumn("Approved", 100),
                new ReportColumn("Pending", 100),
                new ReportColumn("Archived", 100)
            },
            rows.Select(row => (IReadOnlyList<string>)new[]
            {
                row.Category, row.Department, row.Total.ToString(), row.Approved.ToString(),
                row.Pending.ToString(), row.Archived.ToString()
            }).ToArray(),
            new[]
            {
                new KeyValuePair<string, string>("Categories", rows.Length.ToString()),
                new KeyValuePair<string, string>("Documents", documents.Count.ToString())
            });
    }

    private async Task<ReportQueryResult> DocumentsByDepartmentAsync(
        int? departmentId,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.Departments.AsNoTracking().AsQueryable();
        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(department => department.DepartmentId == scopedDepartmentId);
        }

        var departments = await query
            .Select(department => new
            {
                department.DepartmentName,
                department.DepartmentStatus,
                Total = department.Documents.Count,
                Approved = department.Documents.Count(document => document.Status == DocumentStatuses.Approved),
                Pending = department.Documents.Count(document => document.Status == DocumentStatuses.PendingApproval),
                Rejected = department.Documents.Count(document => document.Status == DocumentStatuses.Rejected),
                Archived = department.Documents.Count(document => document.Status == DocumentStatuses.Archived)
            })
            .OrderBy(department => department.DepartmentName)
            .ToListAsync(cancellationToken);

        return new ReportQueryResult(
            new[]
            {
                new ReportColumn("Department", 200),
                new ReportColumn("Status", 100),
                new ReportColumn("Documents", 100),
                new ReportColumn("Approved", 100),
                new ReportColumn("Pending", 100),
                new ReportColumn("Rejected", 100),
                new ReportColumn("Archived", 100)
            },
            departments.Select(row => (IReadOnlyList<string>)new[]
            {
                row.DepartmentName, row.DepartmentStatus, row.Total.ToString(), row.Approved.ToString(),
                row.Pending.ToString(), row.Rejected.ToString(), row.Archived.ToString()
            }).ToArray(),
            new[]
            {
                new KeyValuePair<string, string>("Departments", departments.Count.ToString()),
                new KeyValuePair<string, string>("Documents", departments.Sum(row => row.Total).ToString())
            });
    }

    private async Task<ReportQueryResult> PendingApprovalsAsync(
        int? departmentId,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.ApprovalRequests
            .AsNoTracking()
            .Include(request => request.Document)
                .ThenInclude(document => document.Department)
            .Include(request => request.AssignedApproverUser)
            .Where(request =>
                request.ApprovalStatus == ApprovalRequestStatuses.Pending ||
                request.ApprovalStatus == ApprovalRequestStatuses.Queued);

        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(request => request.Document.DepartmentId == scopedDepartmentId);
        }

        var rows = await query
            .OrderBy(request => request.SubmissionDate)
            .Select(request => new
            {
                request.Document.Title,
                request.Document.ReferenceNo,
                Department = request.Document.Department.DepartmentName,
                Approver = request.AssignedApproverUser.FullName,
                request.WorkflowMode,
                request.ApprovalStatus,
                request.SubmissionDate
            })
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        return new ReportQueryResult(
            new[]
            {
                new ReportColumn("Document", 220),
                new ReportColumn("Reference", 120),
                new ReportColumn("Department", 140),
                new ReportColumn("Approver", 150),
                new ReportColumn("Workflow", 120),
                new ReportColumn("Status", 90),
                new ReportColumn("Submitted", 110),
                new ReportColumn("Days pending", 90)
            },
            rows.Select(row => (IReadOnlyList<string>)new[]
            {
                row.Title, row.ReferenceNo, row.Department, row.Approver, row.WorkflowMode,
                row.ApprovalStatus, row.SubmissionDate.ToString("yyyy-MM-dd"),
                Math.Max(0, (int)(now - row.SubmissionDate).TotalDays).ToString()
            }).ToArray(),
            new[]
            {
                new KeyValuePair<string, string>("Pending approvals", rows.Count.ToString()),
                new KeyValuePair<string, string>("Oldest submission", rows.Count == 0 ? "-" : rows.Min(row => row.SubmissionDate).ToString("yyyy-MM-dd"))
            });
    }

    private async Task<ReportQueryResult> ApprovalHistoryAsync(
        ReportFilter filter,
        int? departmentId,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.ApprovalActions
            .AsNoTracking()
            .Include(action => action.Request)
                .ThenInclude(request => request.Document)
                    .ThenInclude(document => document.Department)
            .Include(action => action.Request)
                .ThenInclude(request => request.Version)
            .Include(action => action.Request)
                .ThenInclude(request => request.AssignedApproverUser)
            .Include(action => action.ActedByUser)
            .Where(action =>
                action.ActionType == ApprovalActionTypes.Approved ||
                action.ActionType == ApprovalActionTypes.Rejected ||
                action.ActionType == ApprovalActionTypes.Cancelled ||
                action.ActionType == ApprovalActionTypes.AutoCancelled);

        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(action => action.Request.Document.DepartmentId == scopedDepartmentId);
        }

        if (filter.FromDate is DateOnly from)
        {
            var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(action => action.ActionDate >= fromUtc);
        }

        if (filter.ToDate is DateOnly to)
        {
            var toUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(action => action.ActionDate < toUtc);
        }

        var rows = await query
            .OrderByDescending(action => action.ActionDate)
            .Select(action => new
            {
                Document = action.Request.Document.Title,
                Reference = action.Request.Document.ReferenceNo,
                Department = action.Request.Document.Department.DepartmentName,
                Version = action.Request.Version.VersionNumber,
                Approver = action.Request.AssignedApproverUser.FullName,
                Actor = action.ActedByUser == null ? "System" : action.ActedByUser.FullName,
                action.ActionType,
                action.ActionDate,
                action.Comments
            })
            .ToListAsync(cancellationToken);

        return new ReportQueryResult(
            new[]
            {
                new ReportColumn("Document", 200),
                new ReportColumn("Reference", 110),
                new ReportColumn("Department", 130),
                new ReportColumn("Version", 70),
                new ReportColumn("Approver", 140),
                new ReportColumn("Actor", 140),
                new ReportColumn("Action", 100),
                new ReportColumn("Date", 110),
                new ReportColumn("Comments", 220)
            },
            rows.Select(row => (IReadOnlyList<string>)new[]
            {
                row.Document, row.Reference, row.Department, "v" + row.Version, row.Approver,
                row.Actor, row.ActionType, row.ActionDate.ToString("yyyy-MM-dd HH:mm"), row.Comments ?? string.Empty
            }).ToArray(),
            new[]
            {
                new KeyValuePair<string, string>("Decisions", rows.Count.ToString()),
                new KeyValuePair<string, string>("Approved", rows.Count(row => row.ActionType == ApprovalActionTypes.Approved).ToString()),
                new KeyValuePair<string, string>("Rejected", rows.Count(row => row.ActionType == ApprovalActionTypes.Rejected).ToString())
            });
    }

    private async Task<ReportQueryResult> ArchivedDocumentsAsync(
        ReportFilter filter,
        int? departmentId,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.ArchiveRecords
            .AsNoTracking()
            .Include(record => record.Document)
                .ThenInclude(document => document.Department)
            .Include(record => record.Document)
                .ThenInclude(document => document.Category)
            .Include(record => record.Version)
            .Include(record => record.ArchivedByUser)
            .AsQueryable();

        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(record => record.Document.DepartmentId == scopedDepartmentId);
        }

        if (filter.FromDate is DateOnly from)
        {
            var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(record => record.ArchiveDate >= fromUtc);
        }

        if (filter.ToDate is DateOnly to)
        {
            var toUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(record => record.ArchiveDate < toUtc);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(record =>
                record.Document.Title.ToLower().Contains(term) ||
                record.Document.ReferenceNo.ToLower().Contains(term));
        }

        var rows = await query
            .OrderByDescending(record => record.ArchiveDate)
            .Select(record => new
            {
                record.Document.Title,
                record.Document.ReferenceNo,
                Department = record.Document.Department.DepartmentName,
                Category = record.Document.Category.CategoryName,
                record.Version.VersionNumber,
                ArchivedBy = record.ArchivedByUser.FullName,
                record.ArchiveDate,
                record.ArchiveReason
            })
            .ToListAsync(cancellationToken);

        return new ReportQueryResult(
            new[]
            {
                new ReportColumn("Document", 220),
                new ReportColumn("Reference", 110),
                new ReportColumn("Department", 130),
                new ReportColumn("Category", 130),
                new ReportColumn("Version", 70),
                new ReportColumn("Archived by", 150),
                new ReportColumn("Archive date", 110),
                new ReportColumn("Reason", 200)
            },
            rows.Select(row => (IReadOnlyList<string>)new[]
            {
                row.Title, row.ReferenceNo, row.Department, row.Category, "v" + row.VersionNumber,
                row.ArchivedBy, row.ArchiveDate.ToString("yyyy-MM-dd"), row.ArchiveReason
            }).ToArray(),
            new[]
            {
                new KeyValuePair<string, string>("Archived records", rows.Count.ToString())
            });
    }

    private async Task<ReportQueryResult> UserActivityAsync(
        ReportFilter filter,
        int? departmentId,
        CancellationToken cancellationToken)
    {
        var usersQuery = _dbContext.Users
            .AsNoTracking()
            .Include(user => user.Department)
            .Include(user => user.RoleAssignments)
                .ThenInclude(assignment => assignment.Role)
            .AsQueryable();

        if (departmentId is int scopedDepartmentId)
        {
            usersQuery = usersQuery.Where(user => user.DepartmentId == scopedDepartmentId);
        }

        var users = await usersQuery.OrderBy(user => user.FullName).ToListAsync(cancellationToken);

        var fromUtc = filter.FromDate?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
            ?? DateTime.UtcNow.AddMonths(-1);
        var toUtc = filter.ToDate?.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
            ?? DateTime.UtcNow;

        var userIds = users.Select(user => user.UserId).ToArray();

        var activityCounts = await _dbContext.ActivityLogs
            .AsNoTracking()
            .Where(log => log.UserId != null && userIds.Contains(log.UserId.Value) &&
                log.ActivityDate >= fromUtc && log.ActivityDate < toUtc)
            .GroupBy(log => log.UserId!.Value)
            .Select(group => new { UserId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.UserId, item => item.Count, cancellationToken);

        var lastLogins = await _dbContext.ActivityLogs
            .AsNoTracking()
            .Where(log => log.UserId != null && userIds.Contains(log.UserId.Value) &&
                log.ActivityType == ActivityTypes.LoginSucceeded)
            .GroupBy(log => log.UserId!.Value)
            .Select(group => new { UserId = group.Key, LastLogin = group.Max(log => log.ActivityDate) })
            .ToDictionaryAsync(item => item.UserId, item => item.LastLogin, cancellationToken);

        var documentCounts = await _dbContext.Documents
            .AsNoTracking()
            .Where(document => userIds.Contains(document.CreatedBy))
            .GroupBy(document => document.CreatedBy)
            .Select(group => new { UserId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.UserId, item => item.Count, cancellationToken);

        var decisionCounts = await _dbContext.ApprovalActions
            .AsNoTracking()
            .Where(action => action.ActedBy != null && userIds.Contains(action.ActedBy.Value) &&
                (action.ActionType == ApprovalActionTypes.Approved ||
                 action.ActionType == ApprovalActionTypes.Rejected) &&
                action.ActionDate >= fromUtc && action.ActionDate < toUtc)
            .GroupBy(action => action.ActedBy!.Value)
            .Select(group => new { UserId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.UserId, item => item.Count, cancellationToken);

        var rows = users.Select(user => new
        {
            user.FullName,
            user.Email,
            Department = user.Department?.DepartmentName ?? "System-wide",
            Roles = string.Join(", ", user.RoleAssignments
                .Where(assignment => assignment.Role is not null)
                .Select(assignment => assignment.Role.RoleName)
                .Distinct()),
            user.AccountStatus,
            LastLogin = lastLogins.TryGetValue(user.UserId, out var last) ? last : (DateTime?)null,
            ActivityCount = activityCounts.GetValueOrDefault(user.UserId),
            Documents = documentCounts.GetValueOrDefault(user.UserId),
            Decisions = decisionCounts.GetValueOrDefault(user.UserId)
        }).ToArray();

        return new ReportQueryResult(
            new[]
            {
                new ReportColumn("User", 170),
                new ReportColumn("Email", 220),
                new ReportColumn("Department", 130),
                new ReportColumn("Roles", 180),
                new ReportColumn("Status", 90),
                new ReportColumn("Last login", 120),
                new ReportColumn("Audit events", 90),
                new ReportColumn("Documents", 90),
                new ReportColumn("Decisions", 90)
            },
            rows.Select(row => (IReadOnlyList<string>)new[]
            {
                row.FullName, row.Email, row.Department, row.Roles, row.AccountStatus,
                row.LastLogin?.ToString("yyyy-MM-dd HH:mm") ?? "Never",
                row.ActivityCount.ToString(), row.Documents.ToString(), row.Decisions.ToString()
            }).ToArray(),
            new[]
            {
                new KeyValuePair<string, string>("Users", rows.Length.ToString()),
                new KeyValuePair<string, string>("Audit events in range", rows.Sum(row => row.ActivityCount).ToString()),
                new KeyValuePair<string, string>("Decisions in range", rows.Sum(row => row.Decisions).ToString())
            });
    }

    private async Task<ReportQueryResult> DepartmentSummaryAsync(
        int? departmentId,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.Departments.AsNoTracking().AsQueryable();
        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(department => department.DepartmentId == scopedDepartmentId);
        }

        var rows = await query
            .OrderBy(department => department.DepartmentName)
            .Select(department => new
            {
                department.DepartmentName,
                department.DepartmentStatus,
                Users = department.Users.Count,
                ActiveUsers = department.Users.Count(user => user.AccountStatus == AccountStatuses.Active),
                Categories = department.Categories.Count,
                Documents = department.Documents.Count,
                Approved = department.Documents.Count(document => document.Status == DocumentStatuses.Approved),
                Pending = department.Documents.Count(document => document.Status == DocumentStatuses.PendingApproval),
                Archived = department.Documents.Count(document => document.Status == DocumentStatuses.Archived)
            })
            .ToListAsync(cancellationToken);

        return new ReportQueryResult(
            new[]
            {
                new ReportColumn("Department", 210),
                new ReportColumn("Status", 90),
                new ReportColumn("Users", 80),
                new ReportColumn("Active users", 90),
                new ReportColumn("Categories", 90),
                new ReportColumn("Documents", 90),
                new ReportColumn("Approved", 90),
                new ReportColumn("Pending", 90),
                new ReportColumn("Archived", 90)
            },
            rows.Select(row => (IReadOnlyList<string>)new[]
            {
                row.DepartmentName, row.DepartmentStatus, row.Users.ToString(), row.ActiveUsers.ToString(),
                row.Categories.ToString(), row.Documents.ToString(), row.Approved.ToString(),
                row.Pending.ToString(), row.Archived.ToString()
            }).ToArray(),
            new[]
            {
                new KeyValuePair<string, string>("Departments", rows.Count.ToString()),
                new KeyValuePair<string, string>("Active departments", rows.Count(row => row.DepartmentStatus == DepartmentStatuses.Active).ToString()),
                new KeyValuePair<string, string>("Documents", rows.Sum(row => row.Documents).ToString())
            });
    }

    private static IQueryable<Document> ApplyDocumentScope(
        IQueryable<Document> query,
        ReportFilter filter,
        int? departmentId)
    {
        if (departmentId is int scopedDepartmentIdForFilter)
        {
            query = query.Where(document => document.DepartmentId == scopedDepartmentIdForFilter);
        }

        if (filter.DepartmentId is int requestedDepartmentId && departmentId is null)
        {
            query = query.Where(document => document.DepartmentId == requestedDepartmentId);
        }

        if (filter.CategoryId is int categoryId)
        {
            query = query.Where(document => document.CategoryId == categoryId);
        }

        if (filter.FromDate is DateOnly from)
        {
            query = query.Where(document => document.DocumentDate >= from);
        }

        if (filter.ToDate is DateOnly to)
        {
            query = query.Where(document => document.DocumentDate <= to);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(document =>
                document.Title.ToLower().Contains(term) ||
                document.ReferenceNo.ToLower().Contains(term) ||
                document.Category.CategoryName.ToLower().Contains(term));
        }

        return query;
    }
}

public sealed class ActivityQueryStore : IActivityQueryStore
{
    private readonly DocuTrackDbContext _dbContext;

    public ActivityQueryStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<ActivityLog>> ListAsync(
        string? search,
        string? activityType,
        DateTime? fromUtc,
        DateTime? toUtc,
        int? departmentId,
        int take,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.ActivityLogs
            .AsNoTracking()
            .Include(log => log.User)
                .ThenInclude(user => user!.Department)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(log =>
                (log.ActivityDetails != null && log.ActivityDetails.ToLower().Contains(term)) ||
                log.ActivityType.ToLower().Contains(term) ||
                (log.User != null && log.User.FullName.ToLower().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(activityType))
        {
            query = query.Where(log => log.ActivityType == activityType);
        }

        if (fromUtc is DateTime from)
        {
            query = query.Where(log => log.ActivityDate >= from);
        }

        if (toUtc is DateTime to)
        {
            query = query.Where(log => log.ActivityDate < to);
        }

        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(log => log.User != null && log.User.DepartmentId == scopedDepartmentId);
        }

        return await query
            .OrderByDescending(log => log.ActivityDate)
            .Take(Math.Clamp(take, 1, 1000))
            .ToListAsync(cancellationToken);
    }
}
