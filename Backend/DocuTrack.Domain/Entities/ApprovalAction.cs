namespace DocuTrack.Domain.Entities;

/// <summary>
/// Records an action in an approval request lifecycle (ActedBy is null for system AutoCancelled events).
/// </summary>
public class ApprovalAction
{
    public int ActionId { get; set; }
    public int RequestId { get; set; }
    public int? ActedBy { get; set; }
    public string ActionType { get; set; } = string.Empty;
    public string? Comments { get; set; }
    public DateTime ActionDate { get; set; }

    public ApprovalRequest Request { get; set; } = null!;
    public User? ActedByUser { get; set; }
}
