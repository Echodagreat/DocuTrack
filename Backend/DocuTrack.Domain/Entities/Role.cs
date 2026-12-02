namespace DocuTrack.Domain.Entities;

/// <summary>
/// Represents a system-level or department-level authorization role.
/// </summary>
public class Role
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string RoleScope { get; set; } = string.Empty;
    public string? Description { get; set; }

    public ICollection<UserRoleAssignment> UserRoleAssignments { get; set; } = new List<UserRoleAssignment>();
}
