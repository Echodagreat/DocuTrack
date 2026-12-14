namespace DocuTrack.Domain.Entities;

/// <summary>
/// Represents a centralized document record belonging to a department and category.
/// </summary>
public class Document
{
    public int DocumentId { get; set; }
    public int DepartmentId { get; set; }
    public int CategoryId { get; set; }
    public int CreatedBy { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string ReferenceNo { get; set; } = string.Empty;
    public DateOnly DocumentDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string VisibilityScope { get; set; } = "Private";
    public bool OfflineAllowed { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Department Department { get; set; } = null!;
    public Category Category { get; set; } = null!;
    public User CreatedByUser { get; set; } = null!;
    public ICollection<DocumentVersion> Versions { get; set; } = new List<DocumentVersion>();
    public ICollection<ApprovalRequest> ApprovalRequests { get; set; } = new List<ApprovalRequest>();
    public ICollection<ArchiveRecord> ArchiveRecords { get; set; } = new List<ArchiveRecord>();
}
