namespace DocuTrack.Domain.Interfaces;

/// <summary>
/// Database-derived dashboard totals. A null department means system-wide data.
/// </summary>
public sealed record DashboardCounts(
    int TotalDepartments,
    int ActiveDepartments,
    int TotalUsers,
    int ActiveUsers,
    int TotalDocuments,
    int PendingApprovals,
    int ArchivedRecords,
    int MyDocuments,
    int MyPendingApprovals,
    IReadOnlyDictionary<string, int> DocumentsByStatus,
    IReadOnlyDictionary<string, int> DocumentsByCategory,
    IReadOnlyDictionary<string, int> MonthlyDocuments);

/// <summary>
/// Read-only query boundary for dashboard and reporting counters.
/// </summary>
public interface IDashboardStore
{
    Task<DashboardCounts> GetCountsAsync(
        int? departmentId,
        int actorUserId,
        CancellationToken cancellationToken = default,
        bool includeDepartmentAdminStats = true,
        bool includeAllDepartmentDocuments = true);
}
