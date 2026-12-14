using DocuTrack.Domain.Constants;

namespace DocuTrack.Application.Security;

public sealed record RoleAssignmentSnapshot(
    int RoleId,
    string RoleName,
    string RoleScope,
    int? DepartmentId);

/// <summary>
/// Server-validated identity, department scope, and role snapshot for the current authenticated user.
/// </summary>
public sealed class CurrentUserContext
{
    public int UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public int? DepartmentId { get; init; }
    public string? DepartmentName { get; init; }
    public string AccountStatus { get; init; } = string.Empty;
    public bool MustChangePassword { get; init; }
    public IReadOnlyList<RoleAssignmentSnapshot> Roles { get; init; } = Array.Empty<RoleAssignmentSnapshot>();

    public bool IsActive =>
        string.Equals(AccountStatus, AccountStatuses.Active, StringComparison.OrdinalIgnoreCase);

    public bool IsSuperAdmin =>
        DepartmentId is null &&
        Roles.Any(r =>
            string.Equals(r.RoleName, RoleNames.SuperAdmin, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(r.RoleScope, RoleScopes.System, StringComparison.OrdinalIgnoreCase) &&
            r.DepartmentId is null);

    public bool HasDepartmentRole(string roleName, int departmentId) =>
        DepartmentId == departmentId &&
        Roles.Any(r =>
            string.Equals(r.RoleName, roleName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(r.RoleScope, RoleScopes.Department, StringComparison.OrdinalIgnoreCase) &&
            r.DepartmentId == departmentId);

    public bool HasAnyDepartmentRole(int departmentId) =>
        DepartmentId == departmentId &&
        Roles.Any(r =>
            string.Equals(r.RoleScope, RoleScopes.Department, StringComparison.OrdinalIgnoreCase) &&
            r.DepartmentId == departmentId);

    public bool IsDepartmentAdmin =>
        DepartmentId is int departmentId &&
        HasDepartmentRole(RoleNames.DepartmentAdmin, departmentId);

    public bool IsApprover =>
        DepartmentId is int departmentId &&
        HasDepartmentRole(RoleNames.Approver, departmentId);

    public bool IsRecordsManager =>
        DepartmentId is int departmentId &&
        HasDepartmentRole(RoleNames.RecordsManager, departmentId);

    public bool HasDepartmentRoleInAnyScope(string roleName) =>
        Roles.Any(r =>
            string.Equals(r.RoleName, roleName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(r.RoleScope, RoleScopes.Department, StringComparison.OrdinalIgnoreCase) &&
            r.DepartmentId == DepartmentId);
}
