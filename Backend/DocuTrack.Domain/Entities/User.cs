namespace DocuTrack.Domain.Entities;

/// <summary>
/// Represents a system user account (nullable DepartmentId supports system-wide Super Admin).
/// </summary>
public class User
{
    public int UserId { get; set; }
    public int? DepartmentId { get; set; }
    public int ScopeDepartmentKey { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string AccountStatus { get; set; } = string.Empty;
    public bool MustChangePassword { get; set; }

    public Department? Department { get; set; }
    public ICollection<UserRoleAssignment> RoleAssignments { get; set; } = new List<UserRoleAssignment>();
    public ICollection<UserRoleAssignment> AssignedRoleAssignments { get; set; } = new List<UserRoleAssignment>();
    public ICollection<Category> CreatedCategories { get; set; } = new List<Category>();
    public ICollection<ApprovalRoutingRule> ApproverRoutingRules { get; set; } = new List<ApprovalRoutingRule>();
    public ICollection<ApprovalRoutingRule> CreatedRoutingRules { get; set; } = new List<ApprovalRoutingRule>();
    public ICollection<Document> CreatedDocuments { get; set; } = new List<Document>();
    public ICollection<DocumentVersion> UploadedVersions { get; set; } = new List<DocumentVersion>();
    public ICollection<ApprovalRequest> SubmittedApprovalRequests { get; set; } = new List<ApprovalRequest>();
    public ICollection<ApprovalRequest> AssignedApprovalRequests { get; set; } = new List<ApprovalRequest>();
    public ICollection<ApprovalAction> ApprovalActions { get; set; } = new List<ApprovalAction>();
    public ICollection<ArchiveRecord> ArchivedRecords { get; set; } = new List<ArchiveRecord>();
    public ICollection<ActivityLog> ActivityLogs { get; set; } = new List<ActivityLog>();
}
