using DocuTrack.Application.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Services;

public sealed record SuperAdminBootstrapResult(
    bool Created,
    string Message,
    int? UserId = null);

public interface ISuperAdminBootstrapService
{
    Task<SuperAdminBootstrapResult> BootstrapDevelopmentSuperAdminAsync(
        bool isDevelopment,
        string? fullName,
        string? email,
        string? password,
        string? runtimeConnectionString,
        CancellationToken cancellationToken = default);

    Task ResetDevelopmentSuperAdminPasswordAsync(
        bool isDevelopment,
        string newPassword,
        string? runtimeConnectionString,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Manages safe, non-hardcoded initialization and development-only reset of the system-wide Super Admin account.
/// </summary>
public sealed class SuperAdminBootstrapService : ISuperAdminBootstrapService
{
    private readonly IUserAuthStore _userAuthStore;
    private readonly IPasswordHashingService _passwordHasher;
    private readonly IActivityAuditStore _auditStore;
    private readonly IDevelopmentDatabaseTargetValidator _databaseTargetValidator;

    public SuperAdminBootstrapService(
        IUserAuthStore userAuthStore,
        IPasswordHashingService passwordHasher,
        IActivityAuditStore auditStore,
        IDevelopmentDatabaseTargetValidator databaseTargetValidator)
    {
        _userAuthStore = userAuthStore;
        _passwordHasher = passwordHasher;
        _auditStore = auditStore;
        _databaseTargetValidator = databaseTargetValidator;
    }

    public async Task<SuperAdminBootstrapResult> BootstrapDevelopmentSuperAdminAsync(
        bool isDevelopment,
        string? fullName,
        string? email,
        string? password,
        string? runtimeConnectionString,
        CancellationToken cancellationToken = default)
    {
        if (!isDevelopment)
        {
            return new SuperAdminBootstrapResult(
                false,
                "Development Super Admin bootstrap is disabled outside Development.");
        }

        if (!_databaseTargetValidator.IsApprovedDevelopmentTarget(runtimeConnectionString))
        {
            return new SuperAdminBootstrapResult(
                false,
                "Development Super Admin bootstrap skipped because the runtime database target is missing or unsafe.");
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return new SuperAdminBootstrapResult(
                false,
                "BootstrapSuperAdmin credentials are not configured in User Secrets or environment variables.");
        }

        if (await _userAuthStore.AnySuperAdminExistsAsync(cancellationToken))
        {
            return new SuperAdminBootstrapResult(
                false,
                "A Super Admin account already exists; bootstrap skipped.");
        }

        return await CreateInitialSuperAdminCoreAsync(
            string.IsNullOrWhiteSpace(fullName) ? "System Super Admin" : fullName.Trim(),
            email,
            password,
            cancellationToken);
    }

    public async Task ResetDevelopmentSuperAdminPasswordAsync(
        bool isDevelopment,
        string newPassword,
        string? runtimeConnectionString,
        CancellationToken cancellationToken = default)
    {
        if (!isDevelopment)
        {
            throw new InvalidOperationException(
                "Development Super Admin password reset is strictly forbidden in non-Development environments.");
        }

        if (!_databaseTargetValidator.IsApprovedDevelopmentTarget(runtimeConnectionString))
        {
            throw new InvalidOperationException(
                "Development Super Admin password reset requires the approved isolated Development database target.");
        }

        PasswordPolicyValidator.ValidateOrThrow(newPassword, "Super Admin password");

        var superAdmin = await _userAuthStore.GetPrimarySuperAdminAsync(cancellationToken)
            ?? throw new InvalidOperationException("No Super Admin account exists to reset.");

        var newHash = _passwordHasher.HashPassword(superAdmin, newPassword);
        await _userAuthStore.UpdatePasswordHashAsync(superAdmin.UserId, newHash, cancellationToken);

        var reloaded = await _userAuthStore.GetByEmailWithAccessAsync(
            superAdmin.Email,
            cancellationToken);
        if (reloaded is null ||
            _passwordHasher.VerifyPassword(reloaded, reloaded.PasswordHash, newPassword) == PasswordCheckResult.Failed)
        {
            throw new InvalidOperationException(
                "The Development Super Admin password reset could not be verified after persistence.");
        }

        await _auditStore.WriteAsync(
            superAdmin.UserId,
            ActivityTypes.SuperAdminPasswordReset,
            "Development Super Admin password was reset via CLI.",
            cancellationToken);
    }

    private async Task<SuperAdminBootstrapResult> CreateInitialSuperAdminCoreAsync(
        string fullName,
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (normalizedEmail.Length > 100 || !normalizedEmail.Contains('@'))
        {
            throw new DomainValidationException("Super Admin email is invalid.");
        }

        if (fullName.Length > 70)
        {
            throw new DomainValidationException("Super Admin full name cannot exceed 70 characters.");
        }

        PasswordPolicyValidator.ValidateOrThrow(password, "Super Admin password");

        var existingByEmail = await _userAuthStore.GetByEmailWithAccessAsync(normalizedEmail, cancellationToken);
        if (existingByEmail is not null)
        {
            throw new InvalidOperationException(
                "Cannot bootstrap Super Admin: an account with the configured email already exists.");
        }

        var superAdminRole = await _userAuthStore.GetRoleByNameAsync(RoleNames.SuperAdmin, cancellationToken)
            ?? throw new InvalidOperationException(
                "Seeded role 'Super Admin' was not found in ROLES. Ensure EF Core migrations are applied.");

        var tempUser = new User
        {
            DepartmentId = null,
            FullName = fullName,
            Email = normalizedEmail,
            AccountStatus = AccountStatuses.Active
        };

        var passwordHash = _passwordHasher.HashPassword(tempUser, password);

        var created = await _userAuthStore.CreateSuperAdminAsync(
            fullName,
            normalizedEmail,
            passwordHash,
            superAdminRole.RoleId,
            cancellationToken);

        await _auditStore.WriteAsync(
            created.UserId,
            ActivityTypes.SuperAdminBootstrapped,
            "Initial system-wide Super Admin account provisioned.",
            cancellationToken);

        return new SuperAdminBootstrapResult(
            true,
            "Initial Super Admin account created successfully.",
            created.UserId);
    }
}
