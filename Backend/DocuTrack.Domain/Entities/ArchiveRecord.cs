namespace DocuTrack.Domain.Entities;

/// <summary>
/// Records the formal archiving of an approved document version.
/// </summary>
public class ArchiveRecord
{
    public int ArchiveId { get; set; }
    public int DocumentId { get; set; }
    public int VersionId { get; set; }
    public int ArchivedBy { get; set; }
    public DateTime ArchiveDate { get; set; }
    public string ArchiveReason { get; set; } = string.Empty;
    public string? Remarks { get; set; }

    public Document Document { get; set; } = null!;
    public DocumentVersion Version { get; set; } = null!;
    public User ArchivedByUser { get; set; } = null!;
}
