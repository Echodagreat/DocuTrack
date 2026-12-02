using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Security;

public interface IDepartmentAuthorizationGuard
{
    Task EnsureDepartmentReadAccessAsync(
        CurrentUserContext actor,
        int targetDepartmentId,
        string resourceDescription,
        CancellationToken cancellationToken = default);

    Task EnsureDepartmentOperationalAccessAsync(
        CurrentUserContext actor,
        int targetDepartmentId,
        string resourceDescription,
        CancellationToken cancellationToken = default,
        params string[] allowedDepartmentRoles);
}

public interface IRoleAssignmentGuard
{
    Task EnsureCanAssignRoleAsync(
        CurrentUserContext actor,
        User targetUser,
        Role targetRole,
        int? assignmentDepartmentId,
        CancellationToken cancellationToken = default);
}

public interface ISelfApprovalGuard
{
    Task EnsureNotSelfApprovalAsync(
        int approverUserId,
        int submittedBy,
        int documentCreatedBy,
        int versionUploadedBy,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Central server-side authorization guards enforcing role scope, department isolation, and self-approval bans.
/// </summary>
public sealed class AuthorizationGuards :
    IDepartmentAuthorizationGuard,
    IRoleAssignmentGuard,
    ISelfApprovalGuard
{
    private readonly IActivityAuditStore _auditStore;

    public AuthorizationGuards(IActivityAuditStore auditStore)
    {
        _auditStore = auditStore;
    }

    public async Task EnsureDepartmentReadAccessAsync(
        CurrentUserContext actor,
        int targetDepartmentId,
        string resourceDescription,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            await LogDeniedAsync(actor.UserId, $"Inactive user attempted to read {resourceDescription}.", cancellationToken);
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (actor.IsSuperAdmin)
        {
            return;
        }

        if (actor.DepartmentId != targetDepartmentId || !actor.HasAnyDepartmentRole(targetDepartmentId))
        {
            await LogDeniedAsync(
                actor.UserId,
                $"Cross-department read denied for {resourceDescription} (TargetDept={targetDepartmentId}, ActorDept={actor.DepartmentId?.ToString() ?? "NULL"}).",
                cancellationToken);
            throw new ForbiddenAccessException("Access to another department's resources is forbidden.");
        }
    }

    public async Task EnsureDepartmentOperationalAccessAsync(
        CurrentUserContext actor,
        int targetDepartmentId,
        string resourceDescription,
        CancellationToken cancellationToken = default,
        params string[] allowedDepartmentRoles)
    {
        if (!actor.IsActive)
        {
            await LogDeniedAsync(actor.UserId, $"Inactive user attempted operational access on {resourceDescription}.", cancellationToken);
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (actor.IsSuperAdmin)
        {
            await LogDeniedAsync(
                actor.UserId,
                $"Super Admin blocked from department operational action on {resourceDescription} (Dept={targetDepartmentId}).",
                cancellationToken);
            throw new ForbiddenAccessException(
                "Super Admin has system governance privileges only and cannot act as a department operational user, approver, or records manager.");
        }

        if (actor.DepartmentId != targetDepartmentId)
        {
            await LogDeniedAsync(
                actor.UserId,
                $"Cross-department write denied on {resourceDescription} (TargetDept={targetDepartmentId}, ActorDept={actor.DepartmentId?.ToString() ?? "NULL"}).",
                cancellationToken);
            throw new ForbiddenAccessException("Access to another department's resources is forbidden.");
        }

        var hasAllowedRole = allowedDepartmentRoles.Length == 0
            ? actor.HasAnyDepartmentRole(targetDepartmentId)
            : allowedDepartmentRoles.Any(role => actor.HasDepartmentRole(role, targetDepartmentId));

        if (!hasAllowedRole)
        {
            await LogDeniedAsync(
                actor.UserId,
                $"Role check denied on {resourceDescription} (Dept={targetDepartmentId}, Required=[{string.Join(",", allowedDepartmentRoles)}]).",
                cancellationToken);
            throw new ForbiddenAccessException("You do not hold the required department role for this operation.");
        }
    }

    public async Task EnsureCanAssignRoleAsync(
        CurrentUserContext actor,
        User targetUser,
        Role targetRole,
        int? assignmentDepartmentId,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            await LogDeniedAsync(actor.UserId, "Inactive user attempted role assignment.", cancellationToken);
            throw new ForbiddenAccessException("Your account is not active.");
        }

        // Validate role-scope and target-user department alignment first.
        if (string.Equals(targetRole.RoleScope, RoleScopes.System, StringComparison.OrdinalIgnoreCase))
        {
            if (targetUser.DepartmentId is not null || assignmentDepartmentId is not null)
            {
                await LogDeniedAsync(
                    actor.UserId,
                    $"Invalid system-role assignment attempted for UserId={targetUser.UserId} with non-null department.",
                    cancellationToken);
                throw new DomainValidationException(
                    "System-scoped roles require both the user and role assignment to have no department (NULL).");
            }
        }
        else if (string.Equals(targetRole.RoleScope, RoleScopes.Department, StringComparison.OrdinalIgnoreCase))
        {
            if (targetUser.DepartmentId is null || assignmentDepartmentId is null || targetUser.DepartmentId != assignmentDepartmentId)
            {
                await LogDeniedAsync(
                    actor.UserId,
                    $"Mismatched department role assignment attempted for UserId={targetUser.UserId}, Role={targetRole.RoleName}.",
                    cancellationToken);
                throw new DomainValidationException(
                    "Department-scoped roles require a valid matching department assignment.");
            }
        }
        else
        {
            throw new DomainValidationException($"Unsupported role scope '{targetRole.RoleScope}'.");
        }

        if (actor.IsSuperAdmin)
        {
            return;
        }

        if (actor.DepartmentId is int actorDeptId &&
            actor.HasDepartmentRole(RoleNames.DepartmentAdmin, actorDeptId))
        {
            if (string.Equals(targetRole.RoleScope, RoleScopes.System, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(targetRole.RoleName, RoleNames.SuperAdmin, StringComparison.OrdinalIgnoreCase))
            {
                await LogDeniedAsync(
                    actor.UserId,
                    $"Department Admin (UserId={actor.UserId}) attempted privilege escalation to assign '{targetRole.RoleName}'.",
                    cancellationToken);
                throw new ForbiddenAccessException(
                    "Department Admins cannot assign Super Admin or system-scoped roles.");
            }

            if (assignmentDepartmentId != actorDeptId || targetUser.DepartmentId != actorDeptId)
            {
                await LogDeniedAsync(
                    actor.UserId,
                    $"Department Admin (UserId={actor.UserId}, Dept={actorDeptId}) attempted cross-department role assignment for Dept={assignmentDepartmentId?.ToString() ?? "NULL"}.",
                    cancellationToken);
                throw new ForbiddenAccessException(
                    "Department Admins cannot assign roles outside their assigned department.");
            }

            return;
        }

        await LogDeniedAsync(
            actor.UserId,
            $"Unauthorized user (UserId={actor.UserId}) attempted to assign role '{targetRole.RoleName}'.",
            cancellationToken);
        throw new ForbiddenAccessException("You are not authorized to assign roles.");
    }

    public async Task EnsureNotSelfApprovalAsync(
        int approverUserId,
        int submittedBy,
        int documentCreatedBy,
        int versionUploadedBy,
        CancellationToken cancellationToken = default)
    {
        if (approverUserId == submittedBy ||
            approverUserId == documentCreatedBy ||
            approverUserId == versionUploadedBy)
        {
            await LogDeniedAsync(
                approverUserId,
                $"Self-approval attempt blocked (Approver={approverUserId}, SubmittedBy={submittedBy}, CreatedBy={documentCreatedBy}, UploadedBy={versionUploadedBy}).",
                cancellationToken);
            throw new ForbiddenAccessException(
                "Self-approval is strictly prohibited. A user cannot approve a document they created, uploaded, or submitted.");
        }
    }

    private Task LogDeniedAsync(int userId, string details, CancellationToken cancellationToken)
    {
        var truncated = details.Length <= 500 ? details : details[..500];
        return _auditStore.WriteAsync(userId, ActivityTypes.AccessDenied, truncated, cancellationToken);
    }
}
