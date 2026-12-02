using DocuTrack.Domain.Entities;

namespace DocuTrack.Domain.Interfaces;

/// <summary>
/// Persistence boundary for user authentication, live role loading, and Super Admin bootstrap operations.
/// </summary>
public interface IUserAuthStore
{
    Task<User?> GetByEmailWithAccessAsync(string normalizedEmail, CancellationToken cancellationToken = default);
    Task<User?> GetByIdWithAccessAsync(int userId, CancellationToken cancellationToken = default);
    Task<bool> AnySuperAdminExistsAsync(CancellationToken cancellationToken = default);
    Task<User?> GetPrimarySuperAdminAsync(CancellationToken cancellationToken = default);
    Task<Role?> GetRoleByNameAsync(string roleName, CancellationToken cancellationToken = default);
    Task<User> CreateSuperAdminAsync(
        string fullName,
        string normalizedEmail,
        string passwordHash,
        int superAdminRoleId,
        CancellationToken cancellationToken = default);
    Task UpdatePasswordHashAsync(int userId, string newPasswordHash, CancellationToken cancellationToken = default);
}
