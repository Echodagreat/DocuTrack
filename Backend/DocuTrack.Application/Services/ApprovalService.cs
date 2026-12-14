using DocuTrack.Application.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Services;

public sealed record RoutingRuleCommand(
    int CategoryId,
    int ApproverUserId,
    string RuleType,
    bool IsActive);

public interface IApprovalService
{
    Task<IReadOnlyList<ApprovalRequest>> ListInboxAsync(
        CurrentUserContext actor,
        bool includeCompleted,
        CancellationToken cancellationToken = default);

    Task<ApprovalRequest> GetAsync(
        CurrentUserContext actor,
        int requestId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApprovalRequest>> SubmitAsync(
        CurrentUserContext actor,
        int documentId,
        int? versionId,
        CancellationToken cancellationToken = default);

    Task<ApprovalRequest> DecideAsync(
        CurrentUserContext actor,
        int requestId,
        string decision,
        string? comments,
        CancellationToken cancellationToken = default);

    Task WithdrawAsync(
        CurrentUserContext actor,
        int documentId,
        string? reason,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApprovalRoutingRuleEntry>> ListRulesAsync(
        CurrentUserContext actor,
        int? categoryId,
        CancellationToken cancellationToken = default);

    Task<ApprovalRoutingRuleEntry> CreateRuleAsync(
        CurrentUserContext actor,
        RoutingRuleCommand command,
        CancellationToken cancellationToken = default);

    Task<ApprovalRoutingRuleEntry> UpdateRuleAsync(
        CurrentUserContext actor,
        int ruleId,
        RoutingRuleCommand command,
        CancellationToken cancellationToken = default);

    Task DeleteRuleAsync(
        CurrentUserContext actor,
        int ruleId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<User>> ListEligibleApproversAsync(
        CurrentUserContext actor,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Approval routing and decision workflow. The backend resolves approvers,
/// snapshots the chosen workflow mode, blocks self-approval, and records every
/// decision and automatic cancellation in the approval history.
/// </summary>
public sealed class ApprovalService : IApprovalService
{
    private readonly IApprovalStore _store;
    private readonly IActivityAuditStore _auditStore;
    private readonly IDepartmentAuthorizationGuard _departmentGuard;
    private readonly ICategoryAccessGuard _categoryGuard;
    private readonly ISelfApprovalGuard _selfApprovalGuard;

    public ApprovalService(
        IApprovalStore store,
        IActivityAuditStore auditStore,
        IDepartmentAuthorizationGuard departmentGuard,
        ICategoryAccessGuard categoryGuard,
        ISelfApprovalGuard selfApprovalGuard)
    {
        _store = store;
        _auditStore = auditStore;
        _departmentGuard = departmentGuard;
        _categoryGuard = categoryGuard;
        _selfApprovalGuard = selfApprovalGuard;
    }

    public Task<IReadOnlyList<ApprovalRequest>> ListInboxAsync(
        CurrentUserContext actor,
        bool includeCompleted,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            throw new ForbiddenAccessException("Your account is not active.");
        }

        return _store.ListInboxAsync(
            new CurrentUserContextView(
                actor.UserId,
                actor.IsSuperAdmin,
                actor.DepartmentId,
                actor.IsDepartmentAdmin,
                actor.IsApprover),
            includeCompleted,
            cancellationToken);
    }

    public async Task<ApprovalRequest> GetAsync(
        CurrentUserContext actor,
        int requestId,
        CancellationToken cancellationToken = default)
    {
        var request = await _store.GetForDecisionAsync(requestId, cancellationToken)
            ?? throw new KeyNotFoundException("Approval request was not found.");

        if (!CanRead(actor, request))
        {
            throw new ForbiddenAccessException("You are not authorized to view this approval request.");
        }

        return request;
    }

    public async Task<IReadOnlyList<ApprovalRequest>> SubmitAsync(
        CurrentUserContext actor,
        int documentId,
        int? versionId,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (actor.IsSuperAdmin)
        {
            throw new ForbiddenAccessException(
                "Super Admin has governance access only and cannot submit documents for approval.");
        }

        var document = await _store.GetDocumentForApprovalAsync(documentId, cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");

        if (actor.DepartmentId != document.DepartmentId)
        {
            throw new ForbiddenAccessException("You cannot submit another department's document.");
        }

        await _departmentGuard.EnsureDepartmentOperationalAccessAsync(
            actor,
            document.DepartmentId,
            "document approval submission",
            cancellationToken,
            RoleNames.DepartmentAdmin,
            RoleNames.DepartmentUser,
            RoleNames.Approver,
            RoleNames.RecordsManager);

        if (document.CreatedBy != actor.UserId && !actor.IsDepartmentAdmin)
        {
            throw new ForbiddenAccessException(
                "Only the document creator or a Department Admin can submit this document for approval.");
        }

        if (document.Status is not (DocumentStatuses.Draft or DocumentStatuses.Rejected))
        {
            throw new DomainValidationException(
                "Only a draft or rejected document can be submitted for approval.");
        }

        var version = versionId is int requestedVersionId
            ? document.Versions.SingleOrDefault(item => item.VersionId == requestedVersionId)
            : document.Versions.OrderByDescending(item => item.VersionNumber).FirstOrDefault();

        if (version is null)
        {
            throw new DomainValidationException("The document has no version available for approval.");
        }

        var rules = await _store.GetActiveRulesAsync(
            document.DepartmentId,
            document.CategoryId,
            cancellationToken);

        if (rules.Count == 0)
        {
            throw new DomainValidationException(
                "No active approval routing rule is configured for this document's category. " +
                "Ask a Department Admin to configure a Primary, Backup, Sequential, ParallelAny, or ParallelAll rule.");
        }

        var plan = await ResolvePlanAsync(actor, document, version, rules, cancellationToken);
        var now = DateTime.UtcNow;
        var requests = new List<ApprovalRequest>(plan.Approvers.Count);

        for (var index = 0; index < plan.Approvers.Count; index++)
        {
            requests.Add(new ApprovalRequest
            {
                DocumentId = document.DocumentId,
                VersionId = version.VersionId,
                SubmittedBy = actor.UserId,
                AssignedApprover = plan.Approvers[index],
                SubmissionDate = now,
                ApprovalStatus = plan.IsSequential && index > 0
                    ? ApprovalRequestStatuses.Queued
                    : ApprovalRequestStatuses.Pending,
                WorkflowMode = plan.Mode
            });
        }

        await _store.SubmitCycleAsync(
            document,
            requests,
            actor.UserId,
            ActivityTypes.DocumentSubmittedForApproval,
            $"Submitted document {document.DocumentId} '{document.Title}' version {version.VersionNumber} " +
            $"for approval using {plan.Mode} with approver(s) [{string.Join(",", plan.Approvers)}].",
            cancellationToken);

        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.DocumentSubmittedForApproval,
            $"Approval cycle created for document {document.DocumentId} version {version.VersionNumber} ({plan.Mode}).",
            cancellationToken);

        return requests;
    }

    public async Task<ApprovalRequest> DecideAsync(
        CurrentUserContext actor,
        int requestId,
        string decision,
        string? comments,
        CancellationToken cancellationToken = default)
    {
        var normalizedDecision = NormalizeDecision(decision);
        var request = await _store.GetForDecisionAsync(requestId, cancellationToken)
            ?? throw new KeyNotFoundException("Approval request was not found.");

        await _selfApprovalGuard.EnsureNotSelfApprovalAsync(actor, request, cancellationToken);
        await _departmentGuard.EnsureAssignedApproverAsync(actor, request, cancellationToken);

        if (request.ApprovalStatus != ApprovalRequestStatuses.Pending)
        {
            throw new DomainValidationException(
                "This approval request is no longer pending. Refresh the list and try again.");
        }

        var cycle = await _store.GetCycleRequestsAsync(
            request.DocumentId,
            request.VersionId,
            cancellationToken);

        var isApproval = normalizedDecision == ApprovalActionTypes.Approved;
        var siblingsToCancel = new List<int>();
        int? nextRequestId = null;
        string documentStatus;

        if (!isApproval)
        {
            documentStatus = DocumentStatuses.Rejected;
            siblingsToCancel.AddRange(cycle
                .Where(item =>
                    item.RequestId != requestId &&
                    item.ApprovalStatus is ApprovalRequestStatuses.Pending or ApprovalRequestStatuses.Queued)
                .Select(item => item.RequestId));
        }
        else
        {
            switch (request.WorkflowMode)
            {
                case ApprovalWorkflowModes.PrimaryBackup:
                    documentStatus = DocumentStatuses.Approved;
                    break;

                case ApprovalWorkflowModes.ParallelAny:
                    documentStatus = DocumentStatuses.Approved;
                    siblingsToCancel.AddRange(cycle
                        .Where(item =>
                            item.RequestId != requestId &&
                            item.ApprovalStatus is ApprovalRequestStatuses.Pending or ApprovalRequestStatuses.Queued)
                        .Select(item => item.RequestId));
                    break;

                case ApprovalWorkflowModes.ParallelAll:
                    documentStatus = cycle
                        .Where(item => item.RequestId != requestId)
                        .All(item => item.ApprovalStatus == ApprovalRequestStatuses.Approved)
                        ? DocumentStatuses.Approved
                        : DocumentStatuses.PendingApproval;
                    break;

                case ApprovalWorkflowModes.Sequential:
                    var next = cycle
                        .Where(item =>
                            item.RequestId != requestId &&
                            item.ApprovalStatus == ApprovalRequestStatuses.Queued)
                        .OrderBy(item => item.RequestId)
                        .FirstOrDefault();
                    nextRequestId = next?.RequestId;
                    documentStatus = next is null
                        ? DocumentStatuses.Approved
                        : DocumentStatuses.PendingApproval;
                    break;

                default:
                    throw new DomainValidationException(
                        "The approval workflow mode recorded for this request is not supported.");
            }
        }

        var auditType = isApproval
            ? ActivityTypes.ApprovalApproved
            : ActivityTypes.ApprovalRejected;

        await _store.DecideAsync(
            requestId,
            isApproval ? ApprovalRequestStatuses.Approved : ApprovalRequestStatuses.Rejected,
            isApproval ? ApprovalActionTypes.Approved : ApprovalActionTypes.Rejected,
            comments,
            siblingsToCancel,
            nextRequestId,
            documentStatus,
            actor.UserId,
            auditType,
            $"Request {requestId} on document {request.DocumentId} was {normalizedDecision} by user {actor.UserId}. " +
            $"Workflow={request.WorkflowMode}, ResultingDocumentStatus={documentStatus}.",
            cancellationToken);

        return await _store.GetForDecisionAsync(requestId, cancellationToken) ?? request;
    }

    public async Task WithdrawAsync(
        CurrentUserContext actor,
        int documentId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        var request = await _store.GetOpenCycleRequestAsync(documentId, cancellationToken)
            ?? throw new DomainValidationException("This document has no open approval cycle to withdraw.");

        var document = request.Document
            ?? throw new KeyNotFoundException("Document was not found.");

        if (actor.IsSuperAdmin ||
            actor.DepartmentId != document.DepartmentId ||
            (document.CreatedBy != actor.UserId && !actor.IsDepartmentAdmin))
        {
            throw new ForbiddenAccessException(
                "Only the submitter or a Department Admin in the document's department can withdraw this approval cycle.");
        }

        await _store.WithdrawAsync(
            request.RequestId,
            actor.UserId,
            $"Withdrew approval cycle for document {documentId}. Reason: {NormalizeComment(reason) ?? "not provided"}.",
            cancellationToken);
    }

    public async Task<IReadOnlyList<ApprovalRoutingRuleEntry>> ListRulesAsync(
        CurrentUserContext actor,
        int? categoryId,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            throw new ForbiddenAccessException("Your account is not active.");
        }

        int? departmentId;
        if (actor.IsSuperAdmin)
        {
            departmentId = null;
        }
        else if (actor.DepartmentId is int actorDepartmentId)
        {
            await _categoryGuard.EnsureCanReadCategoryAsync(actor, actorDepartmentId, cancellationToken);
            departmentId = actorDepartmentId;
        }
        else
        {
            throw new ForbiddenAccessException("Your account has no department scope.");
        }

        return await _store.ListRulesAsync(departmentId, categoryId, cancellationToken);
    }

    public async Task<ApprovalRoutingRuleEntry> CreateRuleAsync(
        CurrentUserContext actor,
        RoutingRuleCommand command,
        CancellationToken cancellationToken = default)
    {
        var departmentId = await EnsureRuleAdministratorAsync(actor, command.CategoryId, cancellationToken);
        var ruleType = NormalizeRuleType(command.RuleType);

        if (!await _store.IsEligibleApproverAsync(command.ApproverUserId, departmentId, cancellationToken))
        {
            throw new DomainValidationException(
                "Select an active Approver who belongs to the same department.");
        }

        if (await _store.RuleExistsAsync(
                command.CategoryId,
                command.ApproverUserId,
                ruleType,
                null,
                cancellationToken))
        {
            throw new DomainValidationException(
                "An equivalent routing rule already exists for this category and approver.");
        }

        var existing = await _store.GetActiveRulesAsync(departmentId, command.CategoryId, cancellationToken);
        EnsureCompatibleWorkflow(existing, ruleType);

        var rule = new ApprovalRoutingRule
        {
            DepartmentId = departmentId,
            CategoryId = command.CategoryId,
            ApproverUserId = command.ApproverUserId,
            CreatedBy = actor.UserId,
            RuleType = ruleType,
            IsActive = command.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        await _store.AddRuleAsync(rule, cancellationToken);
        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.ApprovalRoutingRuleCreated,
            $"Created approval routing rule {rule.RuleId} for category {command.CategoryId}, approver {command.ApproverUserId}, type {ruleType}.",
            cancellationToken);

        return await LoadRuleAsync(rule.RuleId, cancellationToken);
    }

    public async Task<ApprovalRoutingRuleEntry> UpdateRuleAsync(
        CurrentUserContext actor,
        int ruleId,
        RoutingRuleCommand command,
        CancellationToken cancellationToken = default)
    {
        var rule = await _store.GetRuleForUpdateAsync(ruleId, cancellationToken)
            ?? throw new KeyNotFoundException("Approval routing rule was not found.");

        if (actor.IsSuperAdmin || actor.DepartmentId != rule.DepartmentId)
        {
            throw new ForbiddenAccessException(
                "Only a Department Admin in the rule's department can change approval routing.");
        }

        await _categoryGuard.EnsureCanManageCategoryAsync(actor, rule.DepartmentId, cancellationToken);

        if (command.CategoryId != rule.CategoryId)
        {
            throw new DomainValidationException("A routing rule cannot be moved to a different category.");
        }

        var ruleType = NormalizeRuleType(command.RuleType);
        if (!await _store.IsEligibleApproverAsync(command.ApproverUserId, rule.DepartmentId, cancellationToken))
        {
            throw new DomainValidationException(
                "Select an active Approver who belongs to the same department.");
        }

        if (await _store.RuleExistsAsync(
                rule.CategoryId,
                command.ApproverUserId,
                ruleType,
                ruleId,
                cancellationToken))
        {
            throw new DomainValidationException(
                "An equivalent routing rule already exists for this category and approver.");
        }

        var existing = await _store.GetActiveRulesAsync(rule.DepartmentId, rule.CategoryId, cancellationToken);
        EnsureCompatibleWorkflow(
            existing.Where(item => item.RuleId != ruleId).ToArray(),
            ruleType);

        rule.ApproverUserId = command.ApproverUserId;
        rule.RuleType = ruleType;
        rule.IsActive = command.IsActive;

        await _store.UpdateRuleAsync(rule, cancellationToken);
        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.ApprovalRoutingRuleUpdated,
            $"Updated approval routing rule {ruleId}: approver {command.ApproverUserId}, type {ruleType}, active {command.IsActive}.",
            cancellationToken);

        return await LoadRuleAsync(ruleId, cancellationToken);
    }

    public async Task DeleteRuleAsync(
        CurrentUserContext actor,
        int ruleId,
        CancellationToken cancellationToken = default)
    {
        var rule = await _store.GetRuleForUpdateAsync(ruleId, cancellationToken)
            ?? throw new KeyNotFoundException("Approval routing rule was not found.");

        if (actor.IsSuperAdmin || actor.DepartmentId != rule.DepartmentId)
        {
            throw new ForbiddenAccessException(
                "Only a Department Admin in the rule's department can delete approval routing.");
        }

        await _categoryGuard.EnsureCanManageCategoryAsync(actor, rule.DepartmentId, cancellationToken);

        await _store.DeleteRuleAsync(rule, cancellationToken);
        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.ApprovalRoutingRuleDeleted,
            $"Deleted approval routing rule {ruleId} for category {rule.CategoryId}, approver {rule.ApproverUserId}, type {rule.RuleType}.",
            cancellationToken);
    }

    public async Task<IReadOnlyList<User>> ListEligibleApproversAsync(
        CurrentUserContext actor,
        CancellationToken cancellationToken = default)
    {
        if (actor.IsSuperAdmin)
        {
            return Array.Empty<User>();
        }

        if (actor.DepartmentId is not int departmentId)
        {
            throw new ForbiddenAccessException("Your account has no department scope.");
        }

        await _categoryGuard.EnsureCanManageCategoryAsync(actor, departmentId, cancellationToken);
        return await _store.ListEligibleApproversAsync(departmentId, cancellationToken);
    }

    private async Task<(string Mode, bool IsSequential, IReadOnlyList<int> Approvers)> ResolvePlanAsync(
        CurrentUserContext actor,
        Document document,
        DocumentVersion version,
        IReadOnlyList<ApprovalRoutingRule> rules,
        CancellationToken cancellationToken)
    {
        var primary = rules
            .Where(rule => string.Equals(rule.RuleType, RoutingRuleTypes.Primary, StringComparison.OrdinalIgnoreCase))
            .OrderBy(rule => rule.RuleId)
            .ToArray();
        var backup = rules
            .Where(rule => string.Equals(rule.RuleType, RoutingRuleTypes.Backup, StringComparison.OrdinalIgnoreCase))
            .OrderBy(rule => rule.RuleId)
            .ToArray();
        var sequential = rules
            .Where(rule => string.Equals(rule.RuleType, RoutingRuleTypes.Sequential, StringComparison.OrdinalIgnoreCase))
            .OrderBy(rule => rule.RuleId)
            .ToArray();
        var parallelAll = rules
            .Where(rule => string.Equals(rule.RuleType, RoutingRuleTypes.ParallelAll, StringComparison.OrdinalIgnoreCase))
            .OrderBy(rule => rule.RuleId)
            .ToArray();
        var parallelAny = rules
            .Where(rule => string.Equals(rule.RuleType, RoutingRuleTypes.ParallelAny, StringComparison.OrdinalIgnoreCase))
            .OrderBy(rule => rule.RuleId)
            .ToArray();

        var families = new[]
        {
            sequential.Length > 0,
            parallelAll.Length > 0,
            parallelAny.Length > 0
        }.Count(active => active);

        if (families > 1)
        {
            throw new DomainValidationException(
                "Approval routing for this category mixes incompatible workflow modes. " +
                "Use either Sequential, ParallelAll, ParallelAny, or Primary/Backup rules, not a combination.");
        }

        if (sequential.Length > 0)
        {
            var approvers = new List<int>();
            foreach (var rule in sequential)
            {
                EnsureEligibleForSubmission(rule.ApproverUserId, actor, document, version);
                if (!await _store.IsEligibleApproverAsync(
                        rule.ApproverUserId,
                        document.DepartmentId,
                        cancellationToken))
                {
                    throw new DomainValidationException(
                        $"The Sequential approver configured for rule {rule.RuleId} is no longer an active Approver in this department.");
                }

                if (!approvers.Contains(rule.ApproverUserId))
                {
                    approvers.Add(rule.ApproverUserId);
                }
            }

            return (ApprovalWorkflowModes.Sequential, true, approvers);
        }

        if (parallelAll.Length > 0)
        {
            return (ApprovalWorkflowModes.ParallelAll, false,
                await ResolveParallelAsync(parallelAll, actor, document, version, cancellationToken));
        }

        if (parallelAny.Length > 0)
        {
            return (ApprovalWorkflowModes.ParallelAny, false,
                await ResolveParallelAsync(parallelAny, actor, document, version, cancellationToken));
        }

        if (primary.Length > 0 || backup.Length > 0)
        {
            foreach (var rule in primary)
            {
                if (IsEligibleForSubmission(rule.ApproverUserId, actor, document, version) &&
                    await _store.IsEligibleApproverAsync(
                        rule.ApproverUserId,
                        document.DepartmentId,
                        cancellationToken))
                {
                    return (ApprovalWorkflowModes.PrimaryBackup, false, new[] { rule.ApproverUserId });
                }
            }

            foreach (var rule in backup)
            {
                if (IsEligibleForSubmission(rule.ApproverUserId, actor, document, version) &&
                    await _store.IsEligibleApproverAsync(
                        rule.ApproverUserId,
                        document.DepartmentId,
                        cancellationToken))
                {
                    return (ApprovalWorkflowModes.PrimaryBackup, false, new[] { rule.ApproverUserId });
                }
            }

            throw new DomainValidationException(
                "No eligible Primary or Backup approver is available at submission time. " +
                "Resolve the routing configuration or account availability and try again.");
        }

        throw new DomainValidationException("No usable approval routing rule is configured for this category.");
    }

    private async Task<IReadOnlyList<int>> ResolveParallelAsync(
        IReadOnlyList<ApprovalRoutingRule> rules,
        CurrentUserContext actor,
        Document document,
        DocumentVersion version,
        CancellationToken cancellationToken)
    {
        var approvers = new List<int>();
        foreach (var rule in rules)
        {
            EnsureEligibleForSubmission(rule.ApproverUserId, actor, document, version);
            if (!await _store.IsEligibleApproverAsync(
                    rule.ApproverUserId,
                    document.DepartmentId,
                    cancellationToken))
            {
                throw new DomainValidationException(
                    $"An approver configured for rule {rule.RuleId} is no longer an active Approver in this department. " +
                    "Correct the routing configuration before submitting.");
            }

            if (!approvers.Contains(rule.ApproverUserId))
            {
                approvers.Add(rule.ApproverUserId);
            }
        }

        if (approvers.Count == 0)
        {
            throw new DomainValidationException("The parallel workflow has no approvers.");
        }

        return approvers;
    }

    private static void EnsureEligibleForSubmission(
        int approverUserId,
        CurrentUserContext actor,
        Document document,
        DocumentVersion version)
    {
        if (approverUserId == actor.UserId ||
            approverUserId == document.CreatedBy ||
            approverUserId == version.UploadedBy)
        {
            throw new DomainValidationException(
                "Self-approval is prohibited. The submitter, document creator, and version uploader cannot be an approver in the same cycle.");
        }
    }

    private static bool IsEligibleForSubmission(
        int approverUserId,
        CurrentUserContext actor,
        Document document,
        DocumentVersion version) =>
        approverUserId != actor.UserId &&
        approverUserId != document.CreatedBy &&
        approverUserId != version.UploadedBy;

    private async Task<int> EnsureRuleAdministratorAsync(
        CurrentUserContext actor,
        int categoryId,
        CancellationToken cancellationToken)
    {
        if (actor.IsSuperAdmin)
        {
            throw new ForbiddenAccessException(
                "Super Admin has governance access only. Approval routing is administered by Department Admins.");
        }

        if (actor.DepartmentId is not int departmentId)
        {
            throw new ForbiddenAccessException("Your account has no department scope.");
        }

        await _categoryGuard.EnsureCanManageCategoryAsync(actor, departmentId, cancellationToken);

        var category = await _store.GetCategoryAsync(categoryId, departmentId, cancellationToken)
            ?? throw new DomainValidationException(
                "Select a category that belongs to your department.");

        return category.DepartmentId;
    }

    private static string NormalizeRuleType(string ruleType)
    {
        if (string.Equals(ruleType, RoutingRuleTypes.Primary, StringComparison.OrdinalIgnoreCase))
        {
            return RoutingRuleTypes.Primary;
        }

        if (string.Equals(ruleType, RoutingRuleTypes.Backup, StringComparison.OrdinalIgnoreCase))
        {
            return RoutingRuleTypes.Backup;
        }

        if (string.Equals(ruleType, RoutingRuleTypes.Sequential, StringComparison.OrdinalIgnoreCase))
        {
            return RoutingRuleTypes.Sequential;
        }

        if (string.Equals(ruleType, RoutingRuleTypes.ParallelAll, StringComparison.OrdinalIgnoreCase))
        {
            return RoutingRuleTypes.ParallelAll;
        }

        if (string.Equals(ruleType, RoutingRuleTypes.ParallelAny, StringComparison.OrdinalIgnoreCase))
        {
            return RoutingRuleTypes.ParallelAny;
        }

        throw new DomainValidationException(
            "Rule type must be Primary, Backup, Sequential, ParallelAll, or ParallelAny.");
    }

    private static void EnsureCompatibleWorkflow(
        IReadOnlyList<ApprovalRoutingRule> existing,
        string newRuleType)
    {
        static bool IsPrimaryBackup(string type) =>
            string.Equals(type, RoutingRuleTypes.Primary, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(type, RoutingRuleTypes.Backup, StringComparison.OrdinalIgnoreCase);

        if (existing.Count == 0)
        {
            return;
        }

        var existingIsPrimaryBackup = existing.All(rule => IsPrimaryBackup(rule.RuleType));
        var newIsPrimaryBackup = IsPrimaryBackup(newRuleType);

        if (existingIsPrimaryBackup != newIsPrimaryBackup)
        {
            throw new DomainValidationException(
                "This category already uses a different workflow family. " +
                "Primary and Backup can be combined, but Sequential, ParallelAll, and ParallelAny cannot be mixed with them or each other.");
        }

        if (!existingIsPrimaryBackup)
        {
            var existingType = existing[0].RuleType;
            if (!string.Equals(existingType, newRuleType, StringComparison.OrdinalIgnoreCase))
            {
                throw new DomainValidationException(
                    $"This category already uses the {existingType} workflow. Remove those rules before configuring {newRuleType}.");
            }
        }
    }

    private static string NormalizeDecision(string decision)
    {
        if (string.Equals(decision, ApprovalActionTypes.Approved, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(decision, "Approve", StringComparison.OrdinalIgnoreCase))
        {
            return ApprovalActionTypes.Approved;
        }

        if (string.Equals(decision, ApprovalActionTypes.Rejected, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(decision, "Reject", StringComparison.OrdinalIgnoreCase))
        {
            return ApprovalActionTypes.Rejected;
        }

        throw new DomainValidationException("Decision must be Approve or Reject.");
    }

    private static string? NormalizeComment(string? comments)
    {
        if (string.IsNullOrWhiteSpace(comments))
        {
            return null;
        }

        var value = comments.Trim();
        return value.Length > 500 ? value[..500] : value;
    }

    private static bool CanRead(CurrentUserContext actor, ApprovalRequest request)
    {
        if (!actor.IsActive)
        {
            return false;
        }

        if (actor.IsSuperAdmin)
        {
            return true;
        }

        if (request.Document is null || actor.DepartmentId != request.Document.DepartmentId)
        {
            return false;
        }

        return request.AssignedApprover == actor.UserId ||
               request.SubmittedBy == actor.UserId ||
               request.Document.CreatedBy == actor.UserId ||
               actor.IsDepartmentAdmin;
    }

    private async Task<ApprovalRoutingRuleEntry> LoadRuleAsync(
        int ruleId,
        CancellationToken cancellationToken)
    {
        var rules = await _store.ListRulesAsync(null, null, cancellationToken);
        return rules.Single(rule => rule.Rule.RuleId == ruleId);
    }
}
