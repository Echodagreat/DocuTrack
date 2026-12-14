using DocuTrack.Shared.Models.Auth;

namespace DocuTrack.Desktop.ViewModels;

/// <summary>
/// Role checks used for desktop presentation. Backend authorization remains
/// authoritative for every operation.
/// </summary>
internal static class SessionRoleChecks
{
    public static bool IsSuperAdmin(AuthenticatedUserDto? user) =>
        user is not null &&
        user.DepartmentId is null &&
        user.Roles.Any(role =>
            string.Equals(role.RoleName, "Super Admin", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(role.RoleScope, "System", StringComparison.OrdinalIgnoreCase) &&
            role.DepartmentId is null);

    public static bool HasDepartmentRole(AuthenticatedUserDto? user, string roleName) =>
        user?.DepartmentId is int departmentId &&
        user.Roles.Any(role =>
            string.Equals(role.RoleName, roleName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(role.RoleScope, "Department", StringComparison.OrdinalIgnoreCase) &&
            role.DepartmentId == departmentId);
}
