namespace DocuTrack.Domain.Entities;

/// <summary>
/// Represents an organizational department managed by the Super Admin.
/// </summary>
public class Department
{
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string DepartmentStatus { get; set; } = string.Empty;

    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<UserRoleAssignment> UserRoleAssignments { get; set; } = new List<UserRoleAssignment>();
    public ICollection<Category> Categories { get; set; } = new List<Category>();
    public ICollection<ApprovalRoutingRule> ApprovalRoutingRules { get; set; } = new List<ApprovalRoutingRule>();
    public ICollection<Document> Documents { get; set; } = new List<Document>();
}
