namespace DocuTrack.Domain.Entities;

/// <summary>
/// Assigns a role to a user within either system scope (null DepartmentId) or department scope.
/// </summary>
public class UserRoleAssignment
{
    public int AssignmentId { get; set; }
    public int UserId { get; set; }
    public int RoleId { get; set; }
    public int? DepartmentId { get; set; }
    public int ScopeDepartmentKey { get; set; }
    public string AssignmentScope { get; set; } = string.Empty;
    public int? AssignedBy { get; set; }
    public DateTime AssignedAt { get; set; }

    public User User { get; set; } = null!;
    public Role Role { get; set; } = null!;
    public Department? Department { get; set; }
    public User? AssignedByUser { get; set; }
}
