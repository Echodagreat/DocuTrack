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

    Task EnsureAssignedApproverAsync(
        CurrentUserContext actor,
        ApprovalRequest approvalRequest,
        CancellationToken cancellationToken = default);

    Task EnsureCanManageRecordAsync(
        CurrentUserContext actor,
        Document document,
        CancellationToken cancellationToken = default);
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
        CurrentUserContext actor,
        ApprovalRequest approvalRequest,
        CancellationToken cancellationToken = default);
}

public interface IUserAdministrationGuard
{
    Task EnsureCanManageDepartmentUsersAsync(
        CurrentUserContext actor,
        int? targetDepartmentId,
        CancellationToken cancellationToken = default);

    Task EnsureCanManageUserAsync(
        CurrentUserContext actor,
        User targetUser,
        CancellationToken cancellationToken = default);
}

public interface ICategoryAccessGuard
{
    Task EnsureCanReadCategoryAsync(
        CurrentUserContext actor,
        int targetDepartmentId,
        CancellationToken cancellationToken = default);

    Task EnsureCanManageCategoryAsync(
        CurrentUserContext actor,
        int targetDepartmentId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Central server-side authorization guards enforcing role scope, department isolation, and self-approval bans.
/// </summary>
public sealed class AuthorizationGuards :
    IDepartmentAuthorizationGuard,
    IRoleAssignmentGuard,
    ISelfApprovalGuard,
    IUserAdministrationGuard,
    ICategoryAccessGuard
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

    public async Task EnsureAssignedApproverAsync(
        CurrentUserContext actor,
        ApprovalRequest approvalRequest,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(approvalRequest);

        if (!actor.IsActive)
        {
            await LogDeniedAsync(actor.UserId, "Inactive user attempted an approval action.", cancellationToken);
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (actor.IsSuperAdmin ||
            actor.DepartmentId is not int departmentId ||
            approvalRequest.Document is null ||
            approvalRequest.Document.DepartmentId != departmentId ||
            approvalRequest.AssignedApprover != actor.UserId ||
            !actor.HasDepartmentRole(RoleNames.Approver, departmentId))
        {
            await LogDeniedAsync(
                actor.UserId,
                $"Approval action denied for RequestId={approvalRequest.RequestId}.",
                cancellationToken);
            throw new ForbiddenAccessException(
                "Only the assigned Approver for this department can act on the approval request.");
        }
    }

    public async Task EnsureCanManageRecordAsync(
        CurrentUserContext actor,
        Document document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(document);

        if (!actor.IsActive)
        {
            await LogDeniedAsync(actor.UserId, "Inactive user attempted records management.", cancellationToken);
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (actor.IsSuperAdmin ||
            actor.DepartmentId != document.DepartmentId ||
            !actor.HasDepartmentRole(RoleNames.RecordsManager, document.DepartmentId) ||
            !string.Equals(document.Status, DocumentStatuses.Approved, StringComparison.OrdinalIgnoreCase))
        {
            await LogDeniedAsync(
                actor.UserId,
                $"Records management denied for DocumentId={document.DocumentId}, DepartmentId={document.DepartmentId}.",
                cancellationToken);
            throw new ForbiddenAccessException(
                "Records Managers may manage only eligible approved records in their own department.");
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
        CurrentUserContext actor,
        ApprovalRequest approvalRequest,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(approvalRequest);

        await EnsureAssignedApproverAsync(actor, approvalRequest, cancellationToken);

        if (approvalRequest.Document is null || approvalRequest.Version is null)
        {
            await LogDeniedAsync(
                actor.UserId,
                $"Approval request graph was incomplete for RequestId={approvalRequest.RequestId}.",
                cancellationToken);
            throw new ForbiddenAccessException("Approval ownership could not be verified.");
        }

        if (actor.UserId == approvalRequest.SubmittedBy ||
            actor.UserId == approvalRequest.Document.CreatedBy ||
            actor.UserId == approvalRequest.Version.UploadedBy)
        {
            await LogDeniedAsync(
                actor.UserId,
                $"Self-approval attempt blocked for RequestId={approvalRequest.RequestId}.",
                cancellationToken);
            throw new ForbiddenAccessException(
                "Self-approval is strictly prohibited. A user cannot approve a document they created, uploaded, or submitted.");
        }
    }

    public async Task EnsureCanManageDepartmentUsersAsync(
        CurrentUserContext actor,
        int? targetDepartmentId,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            await LogDeniedAsync(actor.UserId, "Inactive user attempted user administration.", cancellationToken);
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (actor.IsSuperAdmin)
        {
            return;
        }

        if (targetDepartmentId is null)
        {
            await LogDeniedAsync(
                actor.UserId,
                "Non-Super-Admin attempted to manage a system-scoped account.",
                cancellationToken);
            throw new ForbiddenAccessException(
                "Only a Super Admin can manage system-scoped accounts without a department.");
        }

        if (IsDepartmentAdministrator(actor) && actor.DepartmentId == targetDepartmentId)
        {
            return;
        }

        await LogDeniedAsync(
            actor.UserId,
            $"User administration denied for Department={targetDepartmentId} (ActorDept={actor.DepartmentId?.ToString() ?? "NULL"}).",
            cancellationToken);
        throw new ForbiddenAccessException(
            "Department Admins may manage only accounts in their own department.");
    }

    public async Task EnsureCanManageUserAsync(
        CurrentUserContext actor,
        User targetUser,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(targetUser);

        if (!actor.IsActive)
        {
            await LogDeniedAsync(actor.UserId, "Inactive user attempted user administration.", cancellationToken);
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (actor.IsSuperAdmin)
        {
            return;
        }

        var targetHoldsSystemRole = targetUser.RoleAssignments.Any(assignment =>
            assignment.Role is not null &&
            string.Equals(assignment.Role.RoleScope, RoleScopes.System, StringComparison.OrdinalIgnoreCase));

        if (IsDepartmentAdministrator(actor) &&
            targetUser.DepartmentId is int targetDepartmentId &&
            targetDepartmentId == actor.DepartmentId &&
            !targetHoldsSystemRole)
        {
            return;
        }

        await LogDeniedAsync(
            actor.UserId,
            $"User administration denied for UserId={targetUser.UserId} (TargetDept={targetUser.DepartmentId?.ToString() ?? "NULL"}).",
            cancellationToken);
        throw new ForbiddenAccessException(
            "Department Admins may manage only non-system accounts in their own department.");
    }

    public async Task EnsureCanReadCategoryAsync(
        CurrentUserContext actor,
        int targetDepartmentId,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            await LogDeniedAsync(actor.UserId, "Inactive user attempted category access.", cancellationToken);
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (actor.IsSuperAdmin)
        {
            return;
        }

        if (actor.DepartmentId == targetDepartmentId &&
            actor.HasAnyDepartmentRole(targetDepartmentId))
        {
            return;
        }

        await LogDeniedAsync(
            actor.UserId,
            $"Cross-department category read denied (TargetDept={targetDepartmentId}, ActorDept={actor.DepartmentId?.ToString() ?? "NULL"}).",
            cancellationToken);
        throw new ForbiddenAccessException("Access to another department's categories is forbidden.");
    }

    public async Task EnsureCanManageCategoryAsync(
        CurrentUserContext actor,
        int targetDepartmentId,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            await LogDeniedAsync(actor.UserId, "Inactive user attempted category administration.", cancellationToken);
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (actor.IsSuperAdmin)
        {
            await LogDeniedAsync(
                actor.UserId,
                $"Super Admin blocked from category administration (Dept={targetDepartmentId}).",
                cancellationToken);
            throw new ForbiddenAccessException(
                "Super Admin has system governance privileges only. Category administration belongs to Department Admins.");
        }

        if (IsDepartmentAdministrator(actor) && actor.DepartmentId == targetDepartmentId)
        {
            return;
        }

        await LogDeniedAsync(
            actor.UserId,
            $"Category administration denied (TargetDept={targetDepartmentId}, ActorDept={actor.DepartmentId?.ToString() ?? "NULL"}).",
            cancellationToken);
        throw new ForbiddenAccessException(
            "Only a Department Admin may manage categories in their own department.");
    }

    private static bool IsDepartmentAdministrator(CurrentUserContext actor) =>
        actor.DepartmentId is int departmentId &&
        actor.HasDepartmentRole(RoleNames.DepartmentAdmin, departmentId);

    private Task LogDeniedAsync(int userId, string details, CancellationToken cancellationToken)
    {
        var truncated = details.Length <= 500 ? details : details[..500];
        return _auditStore.WriteAsync(userId, ActivityTypes.AccessDenied, truncated, cancellationToken);
    }
}
