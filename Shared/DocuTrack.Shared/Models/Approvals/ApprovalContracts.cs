using System.ComponentModel.DataAnnotations;
using DocuTrack.Shared.Models.Documents;

namespace DocuTrack.Shared.Models.Approvals;

/// <summary>
/// One pending (or queued) approval assignment in the signed-in user's inbox.
/// </summary>
public sealed class ApprovalInboxItemDto
{
    public int RequestId { get; init; }
    public int DocumentId { get; init; }
    public string DocumentTitle { get; init; } = string.Empty;
    public string ReferenceNo { get; init; } = string.Empty;
    public int VersionId { get; init; }
    public int VersionNumber { get; init; }
    public string FileName { get; init; } = string.Empty;
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
    public string WorkflowMode { get; init; } = string.Empty;
    public string ApprovalStatus { get; init; } = string.Empty;
    public DateTime SubmissionDate { get; init; }
    public int SubmittedBy { get; init; }
    public string SubmittedByName { get; init; } = string.Empty;
    public int AssignedApprover { get; init; }
    public string AssignedApproverName { get; init; } = string.Empty;
    public string DocumentStatus { get; init; } = string.Empty;
    public string VisibilityScope { get; init; } = "Private";
    public string? LatestComment { get; init; }
    public bool CanDecide { get; init; }
}

public sealed class ApprovalDecisionRequest
{
    [Required]
    public string Decision { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Comments { get; set; }
}

public sealed class SubmitApprovalRequest
{
    public int? VersionId { get; set; }
}

public sealed class WithdrawApprovalRequest
{
    [MaxLength(500)]
    public string? Reason { get; set; }
}

/// <summary>
/// Full approval request detail for the approver's review screen.
/// </summary>
public sealed class ApprovalRequestDetailDto
{
    public ApprovalInboxItemDto Request { get; init; } = new();

    public string DocumentDescription { get; init; } = string.Empty;

    public DateOnly DocumentDate { get; init; }

    public string DocumentCreatedByName { get; init; } = string.Empty;

    public IReadOnlyList<ApprovalActionDto> Actions { get; init; } = Array.Empty<ApprovalActionDto>();
}

public sealed class ApprovalRoutingRuleDto
{
    public int RuleId { get; init; }
    public int DepartmentId { get; init; }
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public int ApproverUserId { get; init; }
    public string ApproverName { get; init; } = string.Empty;
    public string RuleType { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
}

public sealed class CreateRoutingRuleRequest
{
    public int CategoryId { get; set; }

    public int ApproverUserId { get; set; }

    [Required]
    public string RuleType { get; set; } = "Primary";

    public bool IsActive { get; set; } = true;
}

public sealed class UpdateRoutingRuleRequest
{
    public int CategoryId { get; set; }

    public int ApproverUserId { get; set; }

    [Required]
    public string RuleType { get; set; } = "Primary";

    public bool IsActive { get; set; } = true;
}

public sealed class EligibleApproverDto
{
    public int UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public int DepartmentId { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
}
