using DocuTrack.Domain.Entities;

namespace DocuTrack.Domain.Interfaces;

/// <summary>
/// Persistence boundary for administrative user management.
/// </summary>
public interface IUserStore
{
    Task<IReadOnlyList<User>> ListAsync(
        string? search,
        string? roleName,
        string? accountStatus,
        int? departmentId,
        CancellationToken cancellationToken = default);

    Task<User?> GetAsync(
        int userId,
        CancellationToken cancellationToken = default);

    Task<User?> GetForUpdateAsync(
        int userId,
        CancellationToken cancellationToken = default);

    Task<bool> EmailExistsAsync(
        string normalizedEmail,
        int? excludeUserId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts active accounts that hold the system Super Admin role, optionally
    /// excluding one user. Used to protect the last active Super Admin.
    /// </summary>
    Task<int> CountActiveSuperAdminsAsync(
        int? excludeUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Role>> ListRolesAsync(
        CancellationToken cancellationToken = default);

    Task<Role?> GetRoleAsync(
        int roleId,
        CancellationToken cancellationToken = default);

    Task<Department?> GetDepartmentAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Department>> ListDepartmentsAsync(
        CancellationToken cancellationToken = default);

    Task AddAsync(
        User user,
        CancellationToken cancellationToken = default);

    void RemoveRoleAssignments(IEnumerable<UserRoleAssignment> assignments);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
