using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

public sealed class UserStore : IUserStore
{
    private readonly DocuTrackDbContext _dbContext;

    public UserStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<User>> ListAsync(
        string? search,
        string? roleName,
        string? accountStatus,
        int? departmentId,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Users
            .AsNoTracking()
            .Include(user => user.Department)
            .Include(user => user.RoleAssignments)
                .ThenInclude(assignment => assignment.Role)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(user =>
                user.FullName.ToLower().Contains(term) ||
                user.Email.ToLower().Contains(term) ||
                (user.Department != null &&
                 user.Department.DepartmentName.ToLower().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(roleName))
        {
            query = query.Where(user => user.RoleAssignments
                .Any(assignment => assignment.Role.RoleName == roleName));
        }

        if (!string.IsNullOrWhiteSpace(accountStatus))
        {
            query = query.Where(user => user.AccountStatus == accountStatus);
        }

        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(user => user.DepartmentId == scopedDepartmentId);
        }

        return await query
            .OrderBy(user => user.FullName)
            .ToListAsync(cancellationToken);
    }

    public Task<User?> GetAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .AsNoTracking()
            .Include(user => user.Department)
            .Include(user => user.RoleAssignments)
                .ThenInclude(assignment => assignment.Role)
            .SingleOrDefaultAsync(user => user.UserId == userId, cancellationToken);
    }

    public Task<User?> GetForUpdateAsync(
        int userId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .Include(user => user.Department)
            .Include(user => user.RoleAssignments)
                .ThenInclude(assignment => assignment.Role)
            .SingleOrDefaultAsync(user => user.UserId == userId, cancellationToken);
    }

    public Task<bool> EmailExistsAsync(
        string normalizedEmail,
        int? excludeUserId,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Users
            .AsNoTracking()
            .Where(user => user.Email == normalizedEmail);

        if (excludeUserId is int excludedUserId)
        {
            query = query.Where(user => user.UserId != excludedUserId);
        }

        return query.AnyAsync(cancellationToken);
    }

    public Task<int> CountActiveSuperAdminsAsync(
        int? excludeUserId,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Users
            .AsNoTracking()
            .Where(user => user.AccountStatus == AccountStatuses.Active);

        if (excludeUserId is int excludedUserId)
        {
            query = query.Where(user => user.UserId != excludedUserId);
        }

        return query.CountAsync(
            user => user.RoleAssignments.Any(assignment =>
                assignment.Role.RoleName == RoleNames.SuperAdmin &&
                assignment.Role.RoleScope == RoleScopes.System &&
                assignment.DepartmentId == null &&
                assignment.ScopeDepartmentKey == DepartmentScopeKeys.System),
            cancellationToken);
    }

    public async Task<IReadOnlyList<Role>> ListRolesAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Roles
            .AsNoTracking()
            .OrderBy(role => role.RoleScope == RoleScopes.System ? 0 : 1)
            .ThenBy(role => role.RoleId)
            .ToListAsync(cancellationToken);
    }

    public Task<Role?> GetRoleAsync(
        int roleId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Roles
            .AsNoTracking()
            .SingleOrDefaultAsync(role => role.RoleId == roleId, cancellationToken);
    }

    public Task<Department?> GetDepartmentAsync(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Departments
            .AsNoTracking()
            .SingleOrDefaultAsync(
                department => department.DepartmentId == departmentId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<Department>> ListDepartmentsAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Departments
            .AsNoTracking()
            .OrderBy(department => department.DepartmentName)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        User user,
        CancellationToken cancellationToken = default)
    {
        _dbContext.Users.Add(user);
        await SaveChangesAsync(cancellationToken);
    }

    public void RemoveRoleAssignments(IEnumerable<UserRoleAssignment> assignments)
    {
        _dbContext.UserRoleAssignments.RemoveRange(assignments);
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
                "The account changes could not be saved. The email address may already be in use, " +
                "or one of the role assignments is not valid for the selected department.");
        }
    }
}
