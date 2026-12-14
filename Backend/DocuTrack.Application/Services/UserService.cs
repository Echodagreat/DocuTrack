using System.ComponentModel.DataAnnotations;
using DocuTrack.Application.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Services;

public sealed record UserRoleSummary(
    int RoleId,
    string RoleName,
    string RoleScope,
    int? DepartmentId);

public sealed record UserSummary(
    int UserId,
    string FullName,
    string Email,
    int? DepartmentId,
    string? DepartmentName,
    string AccountStatus,
    bool MustChangePassword,
    IReadOnlyList<UserRoleSummary> Roles);

public sealed record AssignableRoleSummary(
    int RoleId,
    string RoleName,
    string RoleScope,
    string? Description);

public sealed record AssignableDepartmentSummary(
    int DepartmentId,
    string DepartmentName,
    string DepartmentStatus);

public sealed record CreateUserCommand(
    string FullName,
    string Email,
    int? DepartmentId,
    IReadOnlyList<int> RoleIds,
    string InitialPassword);

public sealed record UpdateUserCommand(
    string FullName,
    string Email,
    int? DepartmentId,
    IReadOnlyList<int> RoleIds);

public interface IUserService
{
    Task<IReadOnlyList<UserSummary>> ListAsync(
        CurrentUserContext actor,
        string? search,
        string? roleName,
        string? accountStatus,
        CancellationToken cancellationToken = default);

    Task<UserSummary> GetAsync(
        CurrentUserContext actor,
        int userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssignableRoleSummary>> ListAssignableRolesAsync(
        CurrentUserContext actor,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AssignableDepartmentSummary>> ListAssignableDepartmentsAsync(
        CurrentUserContext actor,
        CancellationToken cancellationToken = default);

    Task<UserSummary> CreateAsync(
        CurrentUserContext actor,
        CreateUserCommand command,
        CancellationToken cancellationToken = default);

    Task<UserSummary> UpdateAsync(
        CurrentUserContext actor,
        int userId,
        UpdateUserCommand command,
        CancellationToken cancellationToken = default);

    Task<UserSummary> ChangeStatusAsync(
        CurrentUserContext actor,
        int userId,
        string accountStatus,
        CancellationToken cancellationToken = default);

    Task ResetPasswordAsync(
        CurrentUserContext actor,
        int userId,
        string newPassword,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// User administration rules. Scope authorization is enforced here, not only by
/// hiding controls, and every change is written to the activity log.
/// </summary>
public sealed class UserService : IUserService
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly IUserStore _store;
    private readonly IActivityAuditStore _auditStore;
    private readonly IPasswordHashingService _passwordHasher;
    private readonly IRoleAssignmentGuard _roleGuard;
    private readonly IUserAdministrationGuard _userGuard;

    public UserService(
        IUserStore store,
        IActivityAuditStore auditStore,
        IPasswordHashingService passwordHasher,
        IRoleAssignmentGuard roleGuard,
        IUserAdministrationGuard userGuard)
    {
        _store = store;
        _auditStore = auditStore;
        _passwordHasher = passwordHasher;
        _roleGuard = roleGuard;
        _userGuard = userGuard;
    }

    public async Task<IReadOnlyList<UserSummary>> ListAsync(
        CurrentUserContext actor,
        string? search,
        string? roleName,
        string? accountStatus,
        CancellationToken cancellationToken = default)
    {
        await EnsureAdministratorAsync(actor, cancellationToken);

        var status = NormalizeOptionalStatus(accountStatus);
        var departmentId = actor.IsSuperAdmin ? null : actor.DepartmentId;

        var users = await _store.ListAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            string.IsNullOrWhiteSpace(roleName) ? null : roleName.Trim(),
            status,
            departmentId,
            cancellationToken);

        return users.Select(ToSummary).ToArray();
    }

    public async Task<UserSummary> GetAsync(
        CurrentUserContext actor,
        int userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _store.GetAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException("User account was not found.");

        await _userGuard.EnsureCanManageUserAsync(actor, user, cancellationToken);
        return ToSummary(user);
    }

    public async Task<IReadOnlyList<AssignableRoleSummary>> ListAssignableRolesAsync(
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        await EnsureAdministratorAsync(actor, cancellationToken);

        var roles = await _store.ListRolesAsync(cancellationToken);
        return roles
            .Where(role => actor.IsSuperAdmin ||
                string.Equals(role.RoleScope, RoleScopes.Department, StringComparison.Ordinal))
            .Select(role => new AssignableRoleSummary(
                role.RoleId,
                role.RoleName,
                role.RoleScope,
                role.Description))
            .ToArray();
    }

    public async Task<IReadOnlyList<AssignableDepartmentSummary>> ListAssignableDepartmentsAsync(
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        await EnsureAdministratorAsync(actor, cancellationToken);

        if (!actor.IsSuperAdmin)
        {
            return actor.DepartmentId is int departmentId
                ? new[]
                {
                    new AssignableDepartmentSummary(
                        departmentId,
                        actor.DepartmentName ?? "Assigned department",
                        DepartmentStatuses.Active)
                }
                : Array.Empty<AssignableDepartmentSummary>();
        }

        var departments = await _store.ListDepartmentsAsync(cancellationToken);
        return departments
            .Select(department => new AssignableDepartmentSummary(
                department.DepartmentId,
                department.DepartmentName,
                department.DepartmentStatus))
            .ToArray();
    }

    public async Task<UserSummary> CreateAsync(
        CurrentUserContext actor,
        CreateUserCommand command,
        CancellationToken cancellationToken = default)
    {
        var fullName = NormalizeFullName(command.FullName);
        var email = NormalizeEmail(command.Email);
        PasswordPolicyValidator.ValidateOrThrow(command.InitialPassword, "Initial password");

        await _userGuard.EnsureCanManageDepartmentUsersAsync(
            actor,
            command.DepartmentId,
            cancellationToken);

        if (command.DepartmentId is int departmentId)
        {
            await EnsureActiveDepartmentAsync(departmentId, cancellationToken);
        }

        if (await _store.EmailExistsAsync(email, null, cancellationToken))
        {
            throw new DomainValidationException("An account with this email address already exists.");
        }

        var roles = await ResolveRolesAsync(command.RoleIds, cancellationToken);
        ValidateRoleShape(command.DepartmentId, roles);

        var user = new User
        {
            DepartmentId = command.DepartmentId,
            ScopeDepartmentKey = command.DepartmentId ?? DepartmentScopeKeys.System,
            FullName = fullName,
            Email = email,
            AccountStatus = AccountStatuses.Active,
            MustChangePassword = true,
            PasswordHash = string.Empty
        };

        foreach (var role in roles)
        {
            await _roleGuard.EnsureCanAssignRoleAsync(
                actor,
                user,
                role,
                command.DepartmentId,
                cancellationToken);
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, command.InitialPassword);
        AddAssignments(user, roles, actor.UserId);
        await _store.AddAsync(user, cancellationToken);
        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.UserCreated,
            $"Created user {user.UserId} '{fullName}' ({email}, Department={FormatDepartment(command.DepartmentId)}, Roles=[{FormatRoles(roles)}]).",
            cancellationToken);

        var created = await _store.GetAsync(user.UserId, cancellationToken)
            ?? throw new InvalidOperationException("The created user could not be reloaded.");

        return ToSummary(created);
    }

    public async Task<UserSummary> UpdateAsync(
        CurrentUserContext actor,
        int userId,
        UpdateUserCommand command,
        CancellationToken cancellationToken = default)
    {
        var fullName = NormalizeFullName(command.FullName);
        var email = NormalizeEmail(command.Email);

        var user = await _store.GetForUpdateAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException("User account was not found.");

        await _userGuard.EnsureCanManageUserAsync(actor, user, cancellationToken);
        await _userGuard.EnsureCanManageDepartmentUsersAsync(actor, command.DepartmentId, cancellationToken);

        // ScopeDepartmentKey is part of the approved identity/scope model and is
        // referenced by assignments, routing rules, and records. Department
        // transfers are explicitly not approved in the V1.4 specification, so the
        // current department of an existing account is immutable.
        if (user.DepartmentId != command.DepartmentId)
        {
            throw new DomainValidationException(
                "Changing an existing account's department is not supported by the approved data model. " +
                "Deactivate this account and create a new account in the destination department.");
        }

        if (command.DepartmentId is int newDepartmentId)
        {
            await EnsureActiveDepartmentAsync(newDepartmentId, cancellationToken);
        }

        if (await _store.EmailExistsAsync(email, userId, cancellationToken))
        {
            throw new DomainValidationException("An account with this email address already exists.");
        }

        var roles = await ResolveRolesAsync(command.RoleIds, cancellationToken);
        ValidateRoleShape(command.DepartmentId, roles);

        foreach (var role in roles)
        {
            await _roleGuard.EnsureCanAssignRoleAsync(
                actor,
                user,
                role,
                command.DepartmentId,
                cancellationToken);
        }

        await EnsureSuperAdminContinuityAsync(actor, user, command.DepartmentId, roles, cancellationToken);
        await EnsureSelfProtectionAsync(actor, user, command.DepartmentId, roles);

        var oldName = user.FullName;
        var oldEmail = user.Email;
        var oldRoles = FormatRoles(user.RoleAssignments
            .Where(assignment => assignment.Role is not null)
            .Select(assignment => assignment.Role)
            .ToArray());

        user.FullName = fullName;
        user.Email = email;

        SynchronizeAssignments(user, roles, actor.UserId);
        await _store.SaveChangesAsync(cancellationToken);

        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.UserUpdated,
            $"Updated user {userId}: '{oldName}' -> '{fullName}', {oldEmail} -> {email}, " +
            $"Roles [{oldRoles}] -> [{FormatRoles(roles)}].",
            cancellationToken);

        var updated = await _store.GetAsync(userId, cancellationToken)
            ?? throw new InvalidOperationException("The updated user could not be reloaded.");

        return ToSummary(updated);
    }

    public async Task<UserSummary> ChangeStatusAsync(
        CurrentUserContext actor,
        int userId,
        string accountStatus,
        CancellationToken cancellationToken = default)
    {
        var status = NormalizeRequiredStatus(accountStatus);

        var user = await _store.GetForUpdateAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException("User account was not found.");

        await _userGuard.EnsureCanManageUserAsync(actor, user, cancellationToken);

        if (user.UserId == actor.UserId && status != AccountStatuses.Active)
        {
            throw new DomainValidationException("You cannot deactivate your own account.");
        }

        if (string.Equals(user.AccountStatus, status, StringComparison.Ordinal))
        {
            return ToSummary(await _store.GetAsync(userId, cancellationToken) ?? user);
        }

        var isActiveSuperAdmin =
            string.Equals(user.AccountStatus, AccountStatuses.Active, StringComparison.Ordinal) &&
            user.RoleAssignments.Any(assignment =>
                assignment.Role is not null &&
                string.Equals(assignment.Role.RoleName, RoleNames.SuperAdmin, StringComparison.OrdinalIgnoreCase));

        if (isActiveSuperAdmin && status != AccountStatuses.Active &&
            await _store.CountActiveSuperAdminsAsync(user.UserId, cancellationToken) == 0)
        {
            throw new DomainValidationException(
                "At least one active Super Admin must remain. Activate another Super Admin before changing this account.");
        }

        var previousStatus = user.AccountStatus;
        user.AccountStatus = status;
        await _store.SaveChangesAsync(cancellationToken);

        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.UserStatusChanged,
            $"User {userId} status changed from '{previousStatus}' to '{status}'.",
            cancellationToken);

        return ToSummary(await _store.GetAsync(userId, cancellationToken) ?? user);
    }

    public async Task ResetPasswordAsync(
        CurrentUserContext actor,
        int userId,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        PasswordPolicyValidator.ValidateOrThrow(newPassword, "New password");

        var user = await _store.GetForUpdateAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException("User account was not found.");

        await _userGuard.EnsureCanManageUserAsync(actor, user, cancellationToken);

        user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
        user.MustChangePassword = true;
        await _store.SaveChangesAsync(cancellationToken);

        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.UserPasswordReset,
            $"Administrator reset the password for user {userId} ({user.Email}). The user must change it at next sign-in. Existing sessions were invalidated.",
            cancellationToken);
    }

    private async Task EnsureAdministratorAsync(
        CurrentUserContext actor,
        CancellationToken cancellationToken)
    {
        await _userGuard.EnsureCanManageDepartmentUsersAsync(
            actor,
            actor.IsSuperAdmin ? null : actor.DepartmentId,
            cancellationToken);
    }

    private async Task EnsureActiveDepartmentAsync(
        int departmentId,
        CancellationToken cancellationToken)
    {
        var department = await _store.GetDepartmentAsync(departmentId, cancellationToken)
            ?? throw new DomainValidationException("The selected department was not found.");

        if (!string.Equals(department.DepartmentStatus, DepartmentStatuses.Active, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainValidationException("The selected department is inactive. Activate it before adding users.");
        }
    }

    private async Task EnsureSuperAdminContinuityAsync(
        CurrentUserContext actor,
        User user,
        int? newDepartmentId,
        IReadOnlyList<Role> roles,
        CancellationToken cancellationToken)
    {
        var wasActiveSuperAdmin =
            string.Equals(user.AccountStatus, AccountStatuses.Active, StringComparison.Ordinal) &&
            user.RoleAssignments.Any(assignment =>
                assignment.Role is not null &&
                string.Equals(assignment.Role.RoleName, RoleNames.SuperAdmin, StringComparison.OrdinalIgnoreCase));

        var willBeSuperAdmin = newDepartmentId is null && roles.Any(role =>
            string.Equals(role.RoleName, RoleNames.SuperAdmin, StringComparison.OrdinalIgnoreCase));

        if (!wasActiveSuperAdmin || willBeSuperAdmin)
        {
            return;
        }

        if (user.UserId == actor.UserId)
        {
            throw new DomainValidationException("You cannot remove your own Super Admin role.");
        }

        if (await _store.CountActiveSuperAdminsAsync(user.UserId, cancellationToken) == 0)
        {
            throw new DomainValidationException(
                "At least one active Super Admin must remain. Assign the Super Admin role to another system account first.");
        }
    }

    private static Task EnsureSelfProtectionAsync(
        CurrentUserContext actor,
        User user,
        int? newDepartmentId,
        IReadOnlyList<Role> roles)
    {
        if (user.UserId != actor.UserId)
        {
            return Task.CompletedTask;
        }

        var retainsSuperAdmin = newDepartmentId is null && roles.Any(role =>
            string.Equals(role.RoleName, RoleNames.SuperAdmin, StringComparison.OrdinalIgnoreCase));

        if (!retainsSuperAdmin &&
            user.RoleAssignments.Any(assignment =>
                assignment.Role is not null &&
                string.Equals(assignment.Role.RoleName, RoleNames.SuperAdmin, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainValidationException("You cannot remove your own Super Admin role.");
        }

        return Task.CompletedTask;
    }

    private async Task<IReadOnlyList<Role>> ResolveRolesAsync(
        IReadOnlyList<int> roleIds,
        CancellationToken cancellationToken)
    {
        var distinctIds = roleIds.Where(id => id > 0).Distinct().ToArray();
        if (distinctIds.Length == 0)
        {
            throw new DomainValidationException("Select at least one role.");
        }

        var roles = new List<Role>(distinctIds.Length);
        foreach (var roleId in distinctIds)
        {
            var role = await _store.GetRoleAsync(roleId, cancellationToken)
                ?? throw new DomainValidationException($"Role {roleId} was not found.");
            roles.Add(role);
        }

        return roles;
    }

    private static void ValidateRoleShape(int? departmentId, IReadOnlyList<Role> roles)
    {
        if (departmentId is null)
        {
            if (roles.Any(role => string.Equals(role.RoleScope, RoleScopes.Department, StringComparison.Ordinal)))
            {
                throw new DomainValidationException(
                    "Users without a department can only hold system-scoped roles.");
            }

            if (roles.Any(role => string.Equals(role.RoleName, RoleNames.SuperAdmin, StringComparison.OrdinalIgnoreCase)) &&
                roles.Count != 1)
            {
                throw new DomainValidationException(
                    "The system-scoped Super Admin role cannot be combined with department roles.");
            }

            return;
        }

        if (roles.Any(role => string.Equals(role.RoleScope, RoleScopes.System, StringComparison.Ordinal)))
        {
            throw new DomainValidationException(
                "Department users cannot hold system-scoped roles such as Super Admin.");
        }

        if (roles.Count == 0)
        {
            throw new DomainValidationException("Select at least one department role.");
        }
    }

    private static void AddAssignments(User user, IReadOnlyList<Role> roles, int assignedBy)
    {
        foreach (var role in roles)
        {
            user.RoleAssignments.Add(new UserRoleAssignment
            {
                RoleId = role.RoleId,
                DepartmentId = user.DepartmentId,
                ScopeDepartmentKey = user.ScopeDepartmentKey,
                AssignmentScope = role.RoleScope,
                AssignedBy = assignedBy,
                AssignedAt = DateTime.UtcNow
            });
        }
    }

    private void SynchronizeAssignments(User user, IReadOnlyList<Role> roles, int assignedBy)
    {
        var desiredRoleIds = roles.Select(role => role.RoleId).ToHashSet();

        var removedAssignments = user.RoleAssignments
            .Where(assignment => !desiredRoleIds.Contains(assignment.RoleId))
            .ToList();

        _store.RemoveRoleAssignments(removedAssignments);
        foreach (var assignment in removedAssignments)
        {
            user.RoleAssignments.Remove(assignment);
        }

        var existingRoleIds = user.RoleAssignments.Select(assignment => assignment.RoleId).ToHashSet();
        foreach (var role in roles.Where(role => !existingRoleIds.Contains(role.RoleId)))
        {
            user.RoleAssignments.Add(new UserRoleAssignment
            {
                RoleId = role.RoleId,
                DepartmentId = user.DepartmentId,
                ScopeDepartmentKey = user.ScopeDepartmentKey,
                AssignmentScope = role.RoleScope,
                AssignedBy = assignedBy,
                AssignedAt = DateTime.UtcNow
            });
        }
    }

    private static UserSummary ToSummary(User user) => new(
        user.UserId,
        user.FullName,
        user.Email,
        user.DepartmentId,
        user.Department?.DepartmentName,
        user.AccountStatus,
        user.MustChangePassword,
        user.RoleAssignments
            .Where(assignment => assignment.Role is not null)
            .OrderBy(assignment => assignment.Role.RoleScope == RoleScopes.System ? 0 : 1)
            .ThenBy(assignment => assignment.Role.RoleName)
            .Select(assignment => new UserRoleSummary(
                assignment.RoleId,
                assignment.Role.RoleName,
                assignment.Role.RoleScope,
                assignment.DepartmentId))
            .ToArray());

    private static string NormalizeFullName(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new DomainValidationException("Full name is required.");
        }

        var value = fullName.Trim();
        if (value.Length > 70)
        {
            throw new DomainValidationException("Full name cannot exceed 70 characters.");
        }

        return value;
    }

    private static string NormalizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new DomainValidationException("Email is required.");
        }

        var value = email.Trim();
        if (value.Length > 100)
        {
            throw new DomainValidationException("Email cannot exceed 100 characters.");
        }

        if (!EmailValidator.IsValid(value))
        {
            throw new DomainValidationException("Enter a valid email address.");
        }

        return value.ToLowerInvariant();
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
        if (string.Equals(status, AccountStatuses.Active, StringComparison.OrdinalIgnoreCase))
        {
            return AccountStatuses.Active;
        }

        if (string.Equals(status, AccountStatuses.Inactive, StringComparison.OrdinalIgnoreCase))
        {
            return AccountStatuses.Inactive;
        }

        if (string.Equals(status, AccountStatuses.Locked, StringComparison.OrdinalIgnoreCase))
        {
            return AccountStatuses.Locked;
        }

        throw new DomainValidationException(
            $"Account status must be '{AccountStatuses.Active}', '{AccountStatuses.Inactive}', or '{AccountStatuses.Locked}'.");
    }

    private static string FormatDepartment(int? departmentId) =>
        departmentId?.ToString() ?? "NULL";

    private static string FormatRoles(IReadOnlyList<Role> roles) =>
        roles.Count == 0
            ? string.Empty
            : string.Join(", ", roles.Select(role => role.RoleName));
}
