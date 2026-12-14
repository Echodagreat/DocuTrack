namespace DocuTrack.Shared.Models.Activity;

/// <summary>
/// Read-only audit record returned to administrators.
/// </summary>
public sealed class ActivityLogDto
{
    public int LogId { get; init; }
    public int? UserId { get; init; }
    public string? UserName { get; init; }
    public string ActivityType { get; init; } = string.Empty;
    public string? ActivityDetails { get; init; }
    public DateTime ActivityDate { get; init; }
}
