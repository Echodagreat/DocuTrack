namespace DocuTrack.Domain.Entities;

/// <summary>
/// Configures an approver and workflow rule type for a department category.
/// </summary>
public class ApprovalRoutingRule
{
    public int RuleId { get; set; }
    public int DepartmentId { get; set; }
    public int CategoryId { get; set; }
    public int ApproverUserId { get; set; }
    public int CreatedBy { get; set; }
    public string RuleType { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public Department Department { get; set; } = null!;
    public Category Category { get; set; } = null!;
    public User ApproverUser { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
}
