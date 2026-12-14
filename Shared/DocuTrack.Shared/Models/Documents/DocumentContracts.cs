using System.ComponentModel.DataAnnotations;

namespace DocuTrack.Shared.Models.Documents;

/// <summary>
/// A document row returned to the desktop. Version and approval summaries are
/// included so the list can render without extra requests.
/// </summary>
public sealed class DocumentDto
{
    public int DocumentId { get; init; }
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public int CreatedBy { get; init; }
    public string CreatedByName { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string ReferenceNo { get; init; } = string.Empty;
    public DateOnly DocumentDate { get; init; }
    public string Status { get; init; } = string.Empty;
    public string VisibilityScope { get; init; } = "Private";
    public bool OfflineAllowed { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public int VersionCount { get; init; }
    public int? LatestVersionId { get; init; }
    public int? LatestVersionNumber { get; init; }
    public string? LatestVersionFileName { get; init; }
    public bool CanManage { get; init; }
    public bool CanArchive { get; init; }
    public bool CanSubmit { get; init; }
}

/// <summary>
/// Full document detail including immutable version history, approval history,
/// and archive records.
/// </summary>
public sealed class DocumentDetailDto
{
    public DocumentDto Document { get; init; } = new();
    public IReadOnlyList<DocumentVersionDto> Versions { get; init; } = Array.Empty<DocumentVersionDto>();
    public IReadOnlyList<ApprovalHistoryDto> ApprovalHistory { get; init; } = Array.Empty<ApprovalHistoryDto>();
    public IReadOnlyList<ArchiveRecordDto> ArchiveRecords { get; init; } = Array.Empty<ArchiveRecordDto>();
}

public sealed class DocumentVersionDto
{
    public int VersionId { get; init; }
    public int DocumentId { get; init; }
    public int VersionNumber { get; init; }
    public string FileName { get; init; } = string.Empty;
    public string? ChangeDescription { get; init; }
    public int UploadedBy { get; init; }
    public string UploadedByName { get; init; } = string.Empty;
    public DateTime UploadedAt { get; init; }
    public long FileSizeBytes { get; init; }
}

public sealed class ApprovalHistoryDto
{
    public int RequestId { get; init; }
    public int VersionId { get; init; }
    public int VersionNumber { get; init; }
    public int AssignedApprover { get; init; }
    public string AssignedApproverName { get; init; } = string.Empty;
    public int SubmittedBy { get; init; }
    public string SubmittedByName { get; init; } = string.Empty;
    public DateTime SubmissionDate { get; init; }
    public string ApprovalStatus { get; init; } = string.Empty;
    public string WorkflowMode { get; init; } = string.Empty;
    public string? LatestComment { get; init; }
    public IReadOnlyList<ApprovalActionDto> Actions { get; init; } = Array.Empty<ApprovalActionDto>();
}

public sealed class ApprovalActionDto
{
    public int ActionId { get; init; }
    public int? ActedBy { get; init; }
    public string? ActedByName { get; init; }
    public string ActionType { get; init; } = string.Empty;
    public string? Comments { get; init; }
    public DateTime ActionDate { get; init; }
}

public sealed class ArchiveRecordDto
{
    public int ArchiveId { get; init; }
    public int DocumentId { get; init; }
    public string DocumentTitle { get; init; } = string.Empty;
    public string DepartmentName { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public int VersionId { get; init; }
    public int VersionNumber { get; init; }
    public string ArchivedBy { get; init; } = string.Empty;
    public string ArchivedByName { get; init; } = string.Empty;
    public DateTime ArchiveDate { get; init; }
    public string ArchiveReason { get; init; } = string.Empty;
    public string? Remarks { get; init; }
}

/// <summary>
/// Metadata supplied when registering a document. The desktop sends this as
/// multipart form fields together with the first file version.
/// </summary>
public sealed class CreateDocumentRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(50)]
    public string? ReferenceNo { get; set; }

    public DateOnly DocumentDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public int CategoryId { get; set; }

    /// <summary>
    /// Optional only for system-level callers. Department accounts are pinned to
    /// their own department by the backend.
    /// </summary>
    public int? DepartmentId { get; set; }

    public string VisibilityScope { get; set; } = "Private";

    public bool OfflineAllowed { get; set; }

    [MaxLength(255)]
    public string? ChangeDescription { get; set; }
}

public sealed class UpdateDocumentRequest
{
    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(50)]
    public string? ReferenceNo { get; set; }

    public DateOnly DocumentDate { get; set; }

    public int CategoryId { get; set; }

    public string VisibilityScope { get; set; } = "Private";

    public bool OfflineAllowed { get; set; }
}

public sealed class UploadVersionRequest
{
    [MaxLength(255)]
    public string? ChangeDescription { get; set; }
}

public sealed class ArchiveDocumentRequest
{
    public int DocumentId { get; set; }

    public int? VersionId { get; set; }

    [Required]
    [MaxLength(255)]
    public string ArchiveReason { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Remarks { get; set; }
}
