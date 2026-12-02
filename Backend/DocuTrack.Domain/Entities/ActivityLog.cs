namespace DocuTrack.Domain.Entities;

/// <summary>
/// Stores immutable audit trail entries for user and system activities.
/// </summary>
public class ActivityLog
{
    public int LogId { get; set; }
    public int? UserId { get; set; }
    public string ActivityType { get; set; } = string.Empty;
    public string? ActivityDetails { get; set; }
    public DateTime ActivityDate { get; set; }

    public User? User { get; set; }
}
