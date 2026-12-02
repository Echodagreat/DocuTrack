namespace DocuTrack.Domain.Entities;

/// <summary>
/// Represents an approval assignment for a specific document version and snapshotted workflow cycle.
/// </summary>
public class ApprovalRequest
{
    public int RequestId { get; set; }
    public int DocumentId { get; set; }
    public int VersionId { get; set; }
    public int SubmittedBy { get; set; }
    public int AssignedApprover { get; set; }
    public DateTime SubmissionDate { get; set; }
    public string ApprovalStatus { get; set; } = string.Empty;
    public string WorkflowMode { get; set; } = string.Empty;

    public Document Document { get; set; } = null!;
    public DocumentVersion Version { get; set; } = null!;
    public User SubmittedByUser { get; set; } = null!;
    public User AssignedApproverUser { get; set; } = null!;
    public ICollection<ApprovalAction> ApprovalActions { get; set; } = new List<ApprovalAction>();
}
