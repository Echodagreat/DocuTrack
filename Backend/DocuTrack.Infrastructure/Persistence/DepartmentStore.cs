using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

public sealed class DepartmentStore : IDepartmentStore
{
    private readonly DocuTrackDbContext _dbContext;

    public DepartmentStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<DepartmentListEntry>> ListAsync(
        string? search,
        string? status,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Departments.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(department =>
                department.DepartmentName.ToLower().Contains(term) ||
                (department.Description != null &&
                 department.Description.ToLower().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(department => department.DepartmentStatus == status);
        }

        var departments = await query
            .OrderBy(department => department.DepartmentName)
            .ToListAsync(cancellationToken);

        if (departments.Count == 0)
        {
            return Array.Empty<DepartmentListEntry>();
        }

        var departmentIds = departments
            .Select(department => department.DepartmentId)
            .ToArray();

        var userCounts = await _dbContext.Users
            .AsNoTracking()
            .Where(user => user.DepartmentId != null &&
                departmentIds.Contains(user.DepartmentId.Value))
            .GroupBy(user => user.DepartmentId!.Value)
            .Select(group => new { DepartmentId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(
                item => item.DepartmentId,
                item => item.Count,
                cancellationToken);

        return departments
            .Select(department => new DepartmentListEntry(
                department,
                userCounts.GetValueOrDefault(department.DepartmentId)))
            .ToArray();
    }

    public async Task<DepartmentListEntry?> GetAsync(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        var department = await _dbContext.Departments
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.DepartmentId == departmentId,
                cancellationToken);

        if (department is null)
        {
            return null;
        }

        var userCount = await _dbContext.Users
            .AsNoTracking()
            .CountAsync(
                user => user.DepartmentId == departmentId,
                cancellationToken);

        return new DepartmentListEntry(department, userCount);
    }

    public Task<bool> NameExistsAsync(
        string departmentName,
        int? excludeDepartmentId,
        CancellationToken cancellationToken = default)
    {
        var normalized = departmentName.Trim().ToLowerInvariant();
        var query = _dbContext.Departments
            .AsNoTracking()
            .Where(department => department.DepartmentName.ToLower() == normalized);

        if (excludeDepartmentId is int excluded)
        {
            query = query.Where(department => department.DepartmentId != excluded);
        }

        return query.AnyAsync(cancellationToken);
    }

    public Task<Department?> GetForUpdateAsync(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Departments
            .SingleOrDefaultAsync(
                department => department.DepartmentId == departmentId,
                cancellationToken);
    }

    public async Task AddAsync(
        Department department,
        CancellationToken cancellationToken = default)
    {
        _dbContext.Departments.Add(department);
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException(
                "The department could not be saved. A department with this name may already exist.");
        }
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException(
                "The department could not be saved. A department with this name may already exist.");
        }
    }
}
