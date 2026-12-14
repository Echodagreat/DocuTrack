using DocuTrack.Domain.Entities;

namespace DocuTrack.Domain.Interfaces;

public sealed record ApprovalRoutingRuleEntry(
    ApprovalRoutingRule Rule,
    string CategoryName,
    string ApproverName);

/// <summary>
/// Persistence boundary for approval routing rules, workflow cycles, and actions.
/// </summary>
public interface IApprovalStore
{
    Task<IReadOnlyList<ApprovalRoutingRuleEntry>> ListRulesAsync(
        int? departmentId,
        int? categoryId,
        CancellationToken cancellationToken = default);

    Task<ApprovalRoutingRule?> GetRuleForUpdateAsync(
        int ruleId,
        CancellationToken cancellationToken = default);

    Task<bool> RuleExistsAsync(
        int categoryId,
        int approverUserId,
        string ruleType,
        int? excludeRuleId,
        CancellationToken cancellationToken = default);

    Task AddRuleAsync(
        ApprovalRoutingRule rule,
        CancellationToken cancellationToken = default);

    Task UpdateRuleAsync(
        ApprovalRoutingRule rule,
        CancellationToken cancellationToken = default);

    Task<Category?> GetCategoryAsync(
        int categoryId,
        int departmentId,
        CancellationToken cancellationToken = default);

    Task DeleteRuleAsync(
        ApprovalRoutingRule rule,
        CancellationToken cancellationToken = default);

    Task<Document?> GetDocumentForApprovalAsync(
        int documentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApprovalRoutingRule>> GetActiveRulesAsync(
        int departmentId,
        int categoryId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<User>> ListEligibleApproversAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<bool> IsEligibleApproverAsync(
        int userId,
        int departmentId,
        CancellationToken cancellationToken = default);

    Task SubmitCycleAsync(
        Document document,
        IReadOnlyList<ApprovalRequest> requests,
        int actorUserId,
        string auditType,
        string auditDetails,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApprovalRequest>> ListInboxAsync(
        CurrentUserContextView actor,
        bool includeCompleted,
        CancellationToken cancellationToken = default);

    Task<ApprovalRequest?> GetForDecisionAsync(
        int requestId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApprovalRequest>> GetCycleRequestsAsync(
        int documentId,
        int versionId,
        CancellationToken cancellationToken = default);

    Task<ApprovalRequest?> GetOpenCycleRequestAsync(
        int documentId,
        CancellationToken cancellationToken = default);

    Task DecideAsync(
        int requestId,
        string decisionStatus,
        string actionType,
        string? comments,
        IReadOnlyList<int> siblingRequestIdsToCancel,
        int? nextQueuedRequestId,
        string resultingDocumentStatus,
        int actorUserId,
        string auditType,
        string auditDetails,
        CancellationToken cancellationToken = default);

    Task WithdrawAsync(
        int requestId,
        int actorUserId,
        string auditDetails,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Minimal actor scope passed to the store without creating an Application dependency.
/// </summary>
public sealed record CurrentUserContextView(
    int UserId,
    bool IsSuperAdmin,
    int? DepartmentId,
    bool IsDepartmentAdmin,
    bool IsApprover);
