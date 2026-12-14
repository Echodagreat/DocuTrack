using System.Data;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

public sealed class UserAuthStore : IUserAuthStore
{
    private readonly DocuTrackDbContext _dbContext;

    public UserAuthStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<User?> GetByEmailWithAccessAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .AsNoTracking()
            .Include(user => user.Department)
            .Include(user => user.RoleAssignments)
                .ThenInclude(assignment => assignment.Role)
            .SingleOrDefaultAsync(user => user.Email == normalizedEmail, cancellationToken);
    }

    public Task<User?> GetByIdWithAccessAsync(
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

    public Task<bool> AnySuperAdminExistsAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.UserRoleAssignments
            .AsNoTracking()
            .AnyAsync(
                assignment => assignment.Role.RoleName == RoleNames.SuperAdmin,
                cancellationToken);
    }

    public Task<User?> GetPrimarySuperAdminAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .Include(user => user.Department)
            .Where(user => user.RoleAssignments.Any(
                assignment => assignment.Role.RoleName == RoleNames.SuperAdmin))
            .OrderBy(user => user.UserId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<Role?> GetRoleByNameAsync(
        string roleName,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Roles
            .AsNoTracking()
            .SingleOrDefaultAsync(role => role.RoleName == roleName, cancellationToken);
    }

    public async Task<User> CreateSuperAdminAsync(
        string fullName,
        string normalizedEmail,
        string passwordHash,
        int superAdminRoleId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var superAdminRole = await _dbContext.Roles
            .SingleOrDefaultAsync(
                role => role.RoleId == superAdminRoleId &&
                    role.RoleName == RoleNames.SuperAdmin &&
                    role.RoleScope == RoleScopes.System,
                cancellationToken);
        if (superAdminRole is null)
        {
            throw new InvalidOperationException("The seeded system Super Admin role is not available.");
        }

        var emailExists = await _dbContext.Users
            .AnyAsync(user => user.Email == normalizedEmail, cancellationToken);
        if (emailExists)
        {
            throw new InvalidOperationException("An account with the configured email already exists.");
        }

        var assignmentExists = await _dbContext.UserRoleAssignments
            .AnyAsync(assignment => assignment.RoleId == superAdminRoleId, cancellationToken);
        if (assignmentExists)
        {
            throw new InvalidOperationException("A Super Admin account already exists.");
        }

        var user = new User
        {
            DepartmentId = null,
            ScopeDepartmentKey = DepartmentScopeKeys.System,
            FullName = fullName,
            Email = normalizedEmail,
            PasswordHash = passwordHash,
            AccountStatus = AccountStatuses.Active
        };

        var assignment = new UserRoleAssignment
        {
            User = user,
            RoleId = superAdminRoleId,
            Role = superAdminRole,
            DepartmentId = null,
            ScopeDepartmentKey = DepartmentScopeKeys.System,
            AssignmentScope = RoleScopes.System,
            AssignedBy = null
        };
        user.RoleAssignments.Add(assignment);
        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return user;
    }

    public async Task UpdatePasswordHashAsync(
        int userId,
        string newPasswordHash,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .SingleOrDefaultAsync(account => account.UserId == userId, cancellationToken)
            ?? throw new KeyNotFoundException("User account was not found.");

        user.PasswordHash = newPasswordHash;
        user.MustChangePassword = false;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
