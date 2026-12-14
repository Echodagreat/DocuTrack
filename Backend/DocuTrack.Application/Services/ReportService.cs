using DocuTrack.Application.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Services;

public sealed record ReportDefinition(
    string Key,
    string Title,
    string Description,
    bool SupportsDateRange,
    bool SupportsCategory);

public sealed record ReportResult(
    string ReportKey,
    string Title,
    string Description,
    DateTime GeneratedAtUtc,
    string ScopeLabel,
    IReadOnlyList<string> Filters,
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    IReadOnlyList<KeyValuePair<string, string>> Summary);

public interface IReportService
{
    IReadOnlyList<ReportDefinition> ListDefinitions(CurrentUserContext actor);

    Task<ReportResult> RunAsync(
        CurrentUserContext actor,
        string reportKey,
        DateOnly? fromDate,
        DateOnly? toDate,
        int? departmentId,
        int? categoryId,
        string? search,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Database-backed reporting. Every report is generated from persisted SQL Server
/// rows and is automatically scoped to the signed-in department unless the actor
/// is a system-scoped Super Admin.
/// </summary>
public sealed class ReportService : IReportService
{
    private static readonly ReportDefinition[] Definitions =
    {
        new("document-inventory", "Document inventory",
            "All documents with category, department, status, visibility, and owner.",
            true, true),
        new("documents-by-category", "Documents by category",
            "Document counts grouped by category with status breakdown.",
            true, true),
        new("documents-by-department", "Documents by department",
            "System-wide document counts per department. Available to Super Admin.",
            false, false),
        new("pending-approvals", "Pending approvals",
            "Approval requests that are pending or queued, with age and assigned approver.",
            false, false),
        new("approval-history", "Approval history",
            "Recorded approvals, rejections, and cancellations.",
            true, true),
        new("archived-documents", "Archived documents",
            "Archived records with archive date, reason, and records manager.",
            true, true),
        new("user-activity", "User activity",
            "Per-user audit events, documents created, and approval decisions.",
            true, false),
        new("department-summary", "Department summary",
            "Department-level user, category, and document totals.",
            false, false)
    };

    private readonly IReportStore _store;
    private readonly IActivityAuditStore _auditStore;

    public ReportService(IReportStore store, IActivityAuditStore auditStore)
    {
        _store = store;
        _auditStore = auditStore;
    }

    public IReadOnlyList<ReportDefinition> ListDefinitions(CurrentUserContext actor)
    {
        if (!actor.IsActive)
        {
            throw new ForbiddenAccessException("Your account is not active.");
        }

        return Definitions
            .Where(definition => IsAllowed(actor, definition.Key))
            .ToArray();
    }

    public async Task<ReportResult> RunAsync(
        CurrentUserContext actor,
        string reportKey,
        DateOnly? fromDate,
        DateOnly? toDate,
        int? departmentId,
        int? categoryId,
        string? search,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            throw new ForbiddenAccessException("Your account is not active.");
        }

        var definition = Definitions.SingleOrDefault(item =>
            string.Equals(item.Key, reportKey?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new DomainValidationException($"Unknown report '{reportKey}'.");

        if (!IsAllowed(actor, definition.Key))
        {
            throw new ForbiddenAccessException(
                "Your role is not authorized to generate this report.");
        }

        if (fromDate is DateOnly from && toDate is DateOnly to && from > to)
        {
            throw new DomainValidationException("The report start date cannot be after the end date.");
        }

        int? scopedDepartmentId;
        if (actor.IsSuperAdmin)
        {
            scopedDepartmentId = departmentId;
        }
        else
        {
            if (actor.DepartmentId is not int actorDepartmentId)
            {
                throw new ForbiddenAccessException("Your account has no department scope.");
            }

            if (departmentId is int requested && requested != actorDepartmentId)
            {
                throw new ForbiddenAccessException("Reports for another department are forbidden.");
            }

            scopedDepartmentId = actorDepartmentId;
        }

        var filter = new ReportFilter(
            definition.Key,
            fromDate,
            toDate,
            departmentId,
            categoryId,
            string.IsNullOrWhiteSpace(search) ? null : search.Trim());

        var result = await _store.RunAsync(filter, scopedDepartmentId, cancellationToken);
        var scopeLabel = actor.IsSuperAdmin
            ? "System-wide"
            : actor.DepartmentName ?? "Assigned department";

        var filters = new List<string>();
        if (fromDate is DateOnly f)
        {
            filters.Add("From " + f.ToString("yyyy-MM-dd"));
        }

        if (toDate is DateOnly t)
        {
            filters.Add("To " + t.ToString("yyyy-MM-dd"));
        }

        if (scopedDepartmentId is int scoped)
        {
            filters.Add(actor.IsSuperAdmin ? "Department #" + scoped : "Department");
        }

        if (categoryId is int category)
        {
            filters.Add("Category #" + category);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            filters.Add("Search: " + search.Trim());
        }

        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.ReportGenerated,
            $"Generated report '{definition.Title}' ({definition.Key}) with {result.Rows.Count} row(s), scope={scopeLabel}.",
            cancellationToken);

        return new ReportResult(
            definition.Key,
            definition.Title,
            definition.Description,
            DateTime.UtcNow,
            scopeLabel,
            filters,
            result.Columns,
            result.Rows,
            result.Summary);
    }

    private static bool IsAllowed(CurrentUserContext actor, string reportKey)
    {
        if (actor.IsSuperAdmin)
        {
            return true;
        }

        if (!actor.IsDepartmentAdmin && !actor.IsRecordsManager)
        {
            return false;
        }

        return reportKey switch
        {
            "documents-by-department" => false,
            "user-activity" => actor.IsDepartmentAdmin,
            "department-summary" => actor.IsDepartmentAdmin,
            _ => actor.DepartmentId is not null
        };
    }
}
