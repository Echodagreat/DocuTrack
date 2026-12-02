namespace DocuTrack.Domain.Entities;

/// <summary>
/// Represents an immutable uploaded file version belonging to a document.
/// </summary>
public class DocumentVersion
{
    public int VersionId { get; set; }
    public int DocumentId { get; set; }
    public int UploadedBy { get; set; }
    public int VersionNumber { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string? ChangeDescription { get; set; }
    public DateTime UploadedAt { get; set; }

    public Document Document { get; set; } = null!;
    public User UploadedByUser { get; set; } = null!;
    public ICollection<ApprovalRequest> ApprovalRequests { get; set; } = new List<ApprovalRequest>();
    public ICollection<ArchiveRecord> ArchiveRecords { get; set; } = new List<ArchiveRecord>();
}
