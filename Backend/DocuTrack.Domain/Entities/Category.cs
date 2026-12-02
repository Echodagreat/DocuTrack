namespace DocuTrack.Domain.Entities;

/// <summary>
/// Represents a document category owned by a specific department.
/// </summary>
public class Category
{
    public int CategoryId { get; set; }
    public int DepartmentId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int CreatedBy { get; set; }

    public Department Department { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
    public ICollection<ApprovalRoutingRule> ApprovalRoutingRules { get; set; } = new List<ApprovalRoutingRule>();
    public ICollection<Document> Documents { get; set; } = new List<Document>();
}
