using DocuTrack.Domain.Entities;

namespace DocuTrack.Domain.Interfaces;

/// <summary>
/// A department plus its current user count for administrative listing screens.
/// </summary>
public sealed record DepartmentListEntry(Department Department, int UserCount);

/// <summary>
/// Persistence boundary for department administration.
/// </summary>
public interface IDepartmentStore
{
    Task<IReadOnlyList<DepartmentListEntry>> ListAsync(
        string? search,
        string? status,
        CancellationToken cancellationToken = default);

    Task<DepartmentListEntry?> GetAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<bool> NameExistsAsync(
        string departmentName,
        int? excludeDepartmentId,
        CancellationToken cancellationToken = default);

    Task<Department?> GetForUpdateAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task AddAsync(Department department, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
