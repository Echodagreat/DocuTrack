using DocuTrack.Application.Security;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Services;

public sealed record DashboardSummary(
    bool IsSystemWide,
    int? DepartmentId,
    string? DepartmentName,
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

public interface IDashboardService
{
    Task<DashboardSummary> GetSummaryAsync(
        CurrentUserContext actor,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Builds a dashboard summary from real persisted data, scoped to the actor's
/// department unless the actor is a system-scoped Super Admin.
/// </summary>
public sealed class DashboardService : IDashboardService
{
    private readonly IDashboardStore _store;

    public DashboardService(IDashboardStore store)
    {
        _store = store;
    }

    public async Task<DashboardSummary> GetSummaryAsync(
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        int? departmentId;
        if (actor.IsSuperAdmin)
        {
            departmentId = null;
        }
        else if (actor.DepartmentId is int actorDepartmentId)
        {
            departmentId = actorDepartmentId;
        }
        else
        {
            throw new ForbiddenAccessException(
                "A dashboard summary requires a department-scoped account.");
        }

        var counts = await _store.GetCountsAsync(
            departmentId,
            actor.UserId,
            cancellationToken,
            includeDepartmentAdminStats: actor.IsSuperAdmin || actor.IsDepartmentAdmin,
            includeAllDepartmentDocuments:
                actor.IsSuperAdmin || actor.IsDepartmentAdmin || actor.IsRecordsManager);
        return new DashboardSummary(
            IsSystemWide: departmentId is null,
            DepartmentId: departmentId,
            DepartmentName: departmentId is null ? null : actor.DepartmentName,
            counts.TotalDepartments,
            counts.ActiveDepartments,
            counts.TotalUsers,
            counts.ActiveUsers,
            counts.TotalDocuments,
            counts.PendingApprovals,
            counts.ArchivedRecords,
            counts.MyDocuments,
            counts.MyPendingApprovals,
            counts.DocumentsByStatus,
            counts.DocumentsByCategory,
            counts.MonthlyDocuments);
    }
}
