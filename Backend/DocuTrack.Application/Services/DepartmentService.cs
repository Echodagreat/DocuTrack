using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Services;

public sealed record DepartmentSummary(
    int DepartmentId,
    string DepartmentName,
    string? Description,
    string DepartmentStatus,
    int UserCount);

public interface IDepartmentService
{
    Task<IReadOnlyList<DepartmentSummary>> ListAsync(
        string? search,
        string? status,
        CancellationToken cancellationToken = default);

    Task<DepartmentSummary> GetAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<DepartmentSummary> CreateAsync(
        int actorUserId,
        string departmentName,
        string? description,
        CancellationToken cancellationToken = default);

    Task<DepartmentSummary> UpdateAsync(
        int actorUserId,
        int departmentId,
        string departmentName,
        string? description,
        CancellationToken cancellationToken = default);

    Task<DepartmentSummary> SetStatusAsync(
        int actorUserId,
        int departmentId,
        string departmentStatus,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Department administration rules. System-level department management is
/// authorized by the Super Admin policy at the API boundary; these methods
/// enforce naming, status, and audit rules.
/// </summary>
public sealed class DepartmentService : IDepartmentService
{
    private readonly IDepartmentStore _store;
    private readonly IActivityAuditStore _auditStore;

    public DepartmentService(IDepartmentStore store, IActivityAuditStore auditStore)
    {
        _store = store;
        _auditStore = auditStore;
    }

    public async Task<IReadOnlyList<DepartmentSummary>> ListAsync(
        string? search,
        string? status,
        CancellationToken cancellationToken = default)
    {
        var normalizedStatus = NormalizeOptionalStatus(status);
        var entries = await _store.ListAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            normalizedStatus,
            cancellationToken);

        return entries.Select(ToSummary).ToArray();
    }

    public async Task<DepartmentSummary> GetAsync(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        var entry = await _store.GetAsync(departmentId, cancellationToken)
            ?? throw new KeyNotFoundException("Department was not found.");

        return ToSummary(entry);
    }

    public async Task<DepartmentSummary> CreateAsync(
        int actorUserId,
        string departmentName,
        string? description,
        CancellationToken cancellationToken = default)
    {
        var name = NormalizeName(departmentName);
        var cleanDescription = NormalizeDescription(description);

        if (await _store.NameExistsAsync(name, null, cancellationToken))
        {
            throw new DomainValidationException("A department with this name already exists.");
        }

        var department = new Department
        {
            DepartmentName = name,
            Description = cleanDescription,
            DepartmentStatus = DepartmentStatuses.Active
        };

        await _store.AddAsync(department, cancellationToken);
        await _auditStore.WriteAsync(
            actorUserId,
            ActivityTypes.DepartmentCreated,
            $"Created department '{name}' (DepartmentId={department.DepartmentId}).",
            cancellationToken);

        return new DepartmentSummary(
            department.DepartmentId,
            department.DepartmentName,
            department.Description,
            department.DepartmentStatus,
            0);
    }

    public async Task<DepartmentSummary> UpdateAsync(
        int actorUserId,
        int departmentId,
        string departmentName,
        string? description,
        CancellationToken cancellationToken = default)
    {
        var name = NormalizeName(departmentName);
        var cleanDescription = NormalizeDescription(description);

        var department = await _store.GetForUpdateAsync(departmentId, cancellationToken)
            ?? throw new KeyNotFoundException("Department was not found.");

        if (await _store.NameExistsAsync(name, departmentId, cancellationToken))
        {
            throw new DomainValidationException("A department with this name already exists.");
        }

        var oldName = department.DepartmentName;
        department.DepartmentName = name;
        department.Description = cleanDescription;
        await _store.SaveChangesAsync(cancellationToken);

        await _auditStore.WriteAsync(
            actorUserId,
            ActivityTypes.DepartmentUpdated,
            $"Updated department {departmentId} ('{oldName}' -> '{name}').",
            cancellationToken);

        var entry = await _store.GetAsync(departmentId, cancellationToken);
        return entry is null
            ? new DepartmentSummary(departmentId, name, cleanDescription, department.DepartmentStatus, 0)
            : ToSummary(entry);
    }

    public async Task<DepartmentSummary> SetStatusAsync(
        int actorUserId,
        int departmentId,
        string departmentStatus,
        CancellationToken cancellationToken = default)
    {
        var normalizedStatus = NormalizeRequiredStatus(departmentStatus);
        var department = await _store.GetForUpdateAsync(departmentId, cancellationToken)
            ?? throw new KeyNotFoundException("Department was not found.");

        if (string.Equals(department.DepartmentStatus, normalizedStatus, StringComparison.Ordinal))
        {
            var current = await _store.GetAsync(departmentId, cancellationToken);
            return current is not null
                ? ToSummary(current)
                : new DepartmentSummary(departmentId, department.DepartmentName,
                    department.Description, department.DepartmentStatus, 0);
        }

        var oldStatus = department.DepartmentStatus;
        department.DepartmentStatus = normalizedStatus;
        await _store.SaveChangesAsync(cancellationToken);

        await _auditStore.WriteAsync(
            actorUserId,
            ActivityTypes.DepartmentStatusChanged,
            $"Department {departmentId} status changed from '{oldStatus}' to '{normalizedStatus}'.",
            cancellationToken);

        var entry = await _store.GetAsync(departmentId, cancellationToken);
        return entry is not null
            ? ToSummary(entry)
            : new DepartmentSummary(departmentId, department.DepartmentName,
                department.Description, department.DepartmentStatus, 0);
    }

    private static DepartmentSummary ToSummary(DepartmentListEntry entry) =>
        new(
            entry.Department.DepartmentId,
            entry.Department.DepartmentName,
            entry.Department.Description,
            entry.Department.DepartmentStatus,
            entry.UserCount);

    private static string NormalizeName(string departmentName)
    {
        if (string.IsNullOrWhiteSpace(departmentName))
        {
            throw new DomainValidationException("Department name is required.");
        }

        var name = departmentName.Trim();
        if (name.Length > 70)
        {
            throw new DomainValidationException("Department name cannot exceed 70 characters.");
        }

        return name;
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var clean = description.Trim();
        if (clean.Length > 255)
        {
            throw new DomainValidationException("Department description cannot exceed 255 characters.");
        }

        return clean;
    }

    private static string? NormalizeOptionalStatus(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        return NormalizeRequiredStatus(status);
    }

    private static string NormalizeRequiredStatus(string status)
    {
        if (string.Equals(status, DepartmentStatuses.Active, StringComparison.OrdinalIgnoreCase))
        {
            return DepartmentStatuses.Active;
        }

        if (string.Equals(status, DepartmentStatuses.Inactive, StringComparison.OrdinalIgnoreCase))
        {
            return DepartmentStatuses.Inactive;
        }

        throw new DomainValidationException(
            $"Department status must be '{DepartmentStatuses.Active}' or '{DepartmentStatuses.Inactive}'.");
    }
}
