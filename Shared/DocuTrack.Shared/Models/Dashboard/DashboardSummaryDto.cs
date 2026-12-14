namespace DocuTrack.Shared.Models.Dashboard;

/// <summary>
/// Real database-backed dashboard totals and chart series.
/// Department users receive department-scoped values.
/// </summary>
public sealed class DashboardSummaryDto
{
    public bool IsSystemWide { get; init; }
    public int? DepartmentId { get; init; }
    public string? DepartmentName { get; init; }
    public int TotalDepartments { get; init; }
    public int ActiveDepartments { get; init; }
    public int TotalUsers { get; init; }
    public int ActiveUsers { get; init; }
    public int TotalDocuments { get; init; }
    public int PendingApprovals { get; init; }
    public int ArchivedRecords { get; init; }
    public int MyDocuments { get; init; }
    public int MyPendingApprovals { get; init; }
    public IReadOnlyDictionary<string, int> DocumentsByStatus { get; init; } =
        new Dictionary<string, int>();
    public IReadOnlyDictionary<string, int> DocumentsByCategory { get; init; } =
        new Dictionary<string, int>();
    public IReadOnlyDictionary<string, int> MonthlyDocuments { get; init; } =
        new Dictionary<string, int>();
}
