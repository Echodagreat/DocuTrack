using System.Data;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

public sealed class ApprovalStore : IApprovalStore
{
    private readonly DocuTrackDbContext _dbContext;

    public ApprovalStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<ApprovalRoutingRuleEntry>> ListRulesAsync(
        int? departmentId,
        int? categoryId,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.ApprovalRoutingRules
            .AsNoTracking()
            .Include(rule => rule.Category)
            .Include(rule => rule.ApproverUser)
            .AsQueryable();

        if (departmentId is int scopedDepartmentId)
        {
            query = query.Where(rule => rule.DepartmentId == scopedDepartmentId);
        }

        if (categoryId is int scopedCategoryId)
        {
            query = query.Where(rule => rule.CategoryId == scopedCategoryId);
        }

        var rules = await query
            .OrderBy(rule => rule.Category.CategoryName)
            .ThenBy(rule => rule.RuleId)
            .ToListAsync(cancellationToken);

        return rules.Select(rule => new ApprovalRoutingRuleEntry(
            rule,
            rule.Category?.CategoryName ?? string.Empty,
            rule.ApproverUser?.FullName ?? string.Empty)).ToArray();
    }

    public Task<ApprovalRoutingRule?> GetRuleForUpdateAsync(
        int ruleId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.ApprovalRoutingRules
            .Include(rule => rule.Category)
            .Include(rule => rule.ApproverUser)
            .SingleOrDefaultAsync(rule => rule.RuleId == ruleId, cancellationToken);
    }

    public Task<bool> RuleExistsAsync(
        int categoryId,
        int approverUserId,
        string ruleType,
        int? excludeRuleId,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.ApprovalRoutingRules
            .AsNoTracking()
            .Where(rule =>
                rule.CategoryId == categoryId &&
                rule.ApproverUserId == approverUserId &&
                rule.RuleType == ruleType);

        if (excludeRuleId is int excluded)
        {
            query = query.Where(rule => rule.RuleId != excluded);
        }

        return query.AnyAsync(cancellationToken);
    }

    public async Task AddRuleAsync(
        ApprovalRoutingRule rule,
        CancellationToken cancellationToken = default)
    {
        _dbContext.ApprovalRoutingRules.Add(rule);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateRuleAsync(
        ApprovalRoutingRule rule,
        CancellationToken cancellationToken = default)
    {
        _dbContext.ApprovalRoutingRules.Update(rule);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<Category?> GetCategoryAsync(
        int categoryId,
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Categories
            .AsNoTracking()
            .SingleOrDefaultAsync(
                category => category.CategoryId == categoryId && category.DepartmentId == departmentId,
                cancellationToken);
    }

    public async Task DeleteRuleAsync(
        ApprovalRoutingRule rule,
        CancellationToken cancellationToken = default)
    {
        _dbContext.ApprovalRoutingRules.Remove(rule);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<Document?> GetDocumentForApprovalAsync(
        int documentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Documents
            .Include(document => document.Department)
            .Include(document => document.Category)
            .Include(document => document.CreatedByUser)
            .Include(document => document.Versions)
            .SingleOrDefaultAsync(document => document.DocumentId == documentId, cancellationToken);
    }

    public async Task<IReadOnlyList<ApprovalRoutingRule>> GetActiveRulesAsync(
        int departmentId,
        int categoryId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ApprovalRoutingRules
            .AsNoTracking()
            .Where(rule =>
                rule.DepartmentId == departmentId &&
                rule.CategoryId == categoryId &&
                rule.IsActive)
            .OrderBy(rule => rule.RuleId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<User>> ListEligibleApproversAsync(
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Users
            .AsNoTracking()
            .Include(user => user.Department)
            .Where(user =>
                user.DepartmentId == departmentId &&
                user.AccountStatus == AccountStatuses.Active &&
                user.RoleAssignments.Any(assignment =>
                    assignment.Role.RoleName == RoleNames.Approver &&
                    assignment.Role.RoleScope == RoleScopes.Department &&
                    assignment.DepartmentId == departmentId))
            .OrderBy(user => user.FullName)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> IsEligibleApproverAsync(
        int userId,
        int departmentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .AsNoTracking()
            .AnyAsync(user =>
                user.UserId == userId &&
                user.DepartmentId == departmentId &&
                user.AccountStatus == AccountStatuses.Active &&
                user.RoleAssignments.Any(assignment =>
                    assignment.Role.RoleName == RoleNames.Approver &&
                    assignment.Role.RoleScope == RoleScopes.Department &&
                    assignment.DepartmentId == departmentId),
                cancellationToken);
    }

    public async Task SubmitCycleAsync(
        Document document,
        IReadOnlyList<ApprovalRequest> requests,
        int actorUserId,
        string auditType,
        string auditDetails,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            document.Status = DocumentStatuses.PendingApproval;
            document.UpdatedAt = DateTime.UtcNow;

            foreach (var request in requests)
            {
                request.ApprovalActions.Add(new ApprovalAction
                {
                    ActedBy = actorUserId,
                    ActionType = ApprovalActionTypes.Submitted,
                    Comments = null,
                    ActionDate = DateTime.UtcNow
                });
            }

            _dbContext.ApprovalRequests.AddRange(requests);
            await _dbContext.SaveChangesAsync(cancellationToken);

            _dbContext.ActivityLogs.Add(new ActivityLog
            {
                UserId = actorUserId,
                ActivityType = auditType,
                ActivityDetails = Truncate(auditDetails),
                ActivityDate = DateTime.UtcNow
            });
            await _dbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<IReadOnlyList<ApprovalRequest>> ListInboxAsync(
        CurrentUserContextView actor,
        bool includeCompleted,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.ApprovalRequests
            .AsNoTracking()
            .Include(request => request.Document)
                .ThenInclude(document => document.Department)
            .Include(request => request.Document)
                .ThenInclude(document => document.Category)
            .Include(request => request.Version)
            .Include(request => request.SubmittedByUser)
            .Include(request => request.AssignedApproverUser)
            .Include(request => request.ApprovalActions)
            .AsQueryable();

        if (actor.IsSuperAdmin)
        {
            // System-wide oversight.
        }
        else if (actor.DepartmentId is int departmentId)
        {
            query = query.Where(request => request.Document.DepartmentId == departmentId);

            if (!actor.IsDepartmentAdmin)
            {
                query = query.Where(request => request.AssignedApprover == actor.UserId);
            }
        }
        else
        {
            return Array.Empty<ApprovalRequest>();
        }

        if (!includeCompleted)
        {
            query = query.Where(request =>
                request.ApprovalStatus == ApprovalRequestStatuses.Pending ||
                request.ApprovalStatus == ApprovalRequestStatuses.Queued);
        }

        return await query
            .OrderBy(request => request.ApprovalStatus == ApprovalRequestStatuses.Pending ? 0 : 1)
            .ThenByDescending(request => request.SubmissionDate)
            .ToListAsync(cancellationToken);
    }

    public Task<ApprovalRequest?> GetForDecisionAsync(
        int requestId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.ApprovalRequests
            .Include(request => request.Document)
                .ThenInclude(document => document.Department)
            .Include(request => request.Document)
                .ThenInclude(document => document.Category)
            .Include(request => request.Document)
                .ThenInclude(document => document.CreatedByUser)
            .Include(request => request.Version)
            .Include(request => request.SubmittedByUser)
            .Include(request => request.AssignedApproverUser)
            .Include(request => request.ApprovalActions)
            .SingleOrDefaultAsync(request => request.RequestId == requestId, cancellationToken);
    }

    public async Task<IReadOnlyList<ApprovalRequest>> GetCycleRequestsAsync(
        int documentId,
        int versionId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ApprovalRequests
            .Include(request => request.Document)
            .Include(request => request.Version)
            .Include(request => request.SubmittedByUser)
            .Include(request => request.AssignedApproverUser)
            .Include(request => request.ApprovalActions)
            .Where(request => request.DocumentId == documentId && request.VersionId == versionId)
            .OrderBy(request => request.RequestId)
            .ToListAsync(cancellationToken);
    }

    public Task<ApprovalRequest?> GetOpenCycleRequestAsync(
        int documentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.ApprovalRequests
            .Include(request => request.Document)
            .Include(request => request.Version)
            .Include(request => request.SubmittedByUser)
            .Include(request => request.AssignedApproverUser)
            .Include(request => request.ApprovalActions)
            .Where(request =>
                request.DocumentId == documentId &&
                (request.ApprovalStatus == ApprovalRequestStatuses.Pending ||
                 request.ApprovalStatus == ApprovalRequestStatuses.Queued))
            .OrderBy(request => request.RequestId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task DecideAsync(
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
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var request = await _dbContext.ApprovalRequests
                .Include(item => item.Document)
                .SingleOrDefaultAsync(item => item.RequestId == requestId, cancellationToken)
                ?? throw new KeyNotFoundException("Approval request was not found.");

            if (request.ApprovalStatus != ApprovalRequestStatuses.Pending)
            {
                throw new DomainValidationException(
                    "This approval request is no longer pending. Refresh the list and try again.");
            }

            request.ApprovalStatus = decisionStatus;
            request.ApprovalActions.Add(new ApprovalAction
            {
                ActedBy = actorUserId,
                ActionType = actionType,
                Comments = NormalizeComment(comments),
                ActionDate = DateTime.UtcNow
            });

            await CancelSiblingsAsync(siblingRequestIdsToCancel, requestId, cancellationToken);

            if (nextQueuedRequestId is int nextId)
            {
                var next = await _dbContext.ApprovalRequests
                    .SingleOrDefaultAsync(item => item.RequestId == nextId, cancellationToken)
                    ?? throw new DomainValidationException("The next approval stage was not found.");

                if (next.ApprovalStatus != ApprovalRequestStatuses.Queued)
                {
                    throw new DomainValidationException(
                        "The next approval stage is no longer queued. Refresh and try again.");
                }

                next.ApprovalStatus = ApprovalRequestStatuses.Pending;
            }

            var document = request.Document
                ?? await _dbContext.Documents.SingleAsync(
                    item => item.DocumentId == request.DocumentId,
                    cancellationToken);
            document.Status = resultingDocumentStatus;
            document.UpdatedAt = DateTime.UtcNow;

            _dbContext.ActivityLogs.Add(new ActivityLog
            {
                UserId = actorUserId,
                ActivityType = auditType,
                ActivityDetails = Truncate(auditDetails),
                ActivityDate = DateTime.UtcNow
            });

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task WithdrawAsync(
        int requestId,
        int actorUserId,
        string auditDetails,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var request = await _dbContext.ApprovalRequests
                .Include(item => item.Document)
                .SingleOrDefaultAsync(item => item.RequestId == requestId, cancellationToken)
                ?? throw new KeyNotFoundException("Approval request was not found.");

            if (request.ApprovalStatus is not (ApprovalRequestStatuses.Pending or ApprovalRequestStatuses.Queued))
            {
                throw new DomainValidationException("Only a pending or queued approval cycle can be withdrawn.");
            }

            var cycle = await _dbContext.ApprovalRequests
                .Where(item =>
                    item.DocumentId == request.DocumentId &&
                    item.VersionId == request.VersionId &&
                    (item.ApprovalStatus == ApprovalRequestStatuses.Pending ||
                     item.ApprovalStatus == ApprovalRequestStatuses.Queued))
                .ToListAsync(cancellationToken);

            foreach (var item in cycle)
            {
                item.ApprovalStatus = ApprovalRequestStatuses.Cancelled;
                item.ApprovalActions.Add(new ApprovalAction
                {
                    ActedBy = item.RequestId == requestId ? actorUserId : null,
                    ActionType = item.RequestId == requestId
                        ? ApprovalActionTypes.Cancelled
                        : ApprovalActionTypes.AutoCancelled,
                    Comments = item.RequestId == requestId ? NormalizeComment(auditDetails) : null,
                    ActionDate = DateTime.UtcNow
                });
            }

            if (request.Document is not null)
            {
                request.Document.Status = DocumentStatuses.Draft;
                request.Document.UpdatedAt = DateTime.UtcNow;
            }

            _dbContext.ActivityLogs.Add(new ActivityLog
            {
                UserId = actorUserId,
                ActivityType = ActivityTypes.ApprovalWithdrawn,
                ActivityDetails = Truncate(auditDetails),
                ActivityDate = DateTime.UtcNow
            });

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task CancelSiblingsAsync(
        IReadOnlyList<int> siblingRequestIds,
        int currentRequestId,
        CancellationToken cancellationToken)
    {
        if (siblingRequestIds.Count == 0)
        {
            return;
        }

        var siblings = await _dbContext.ApprovalRequests
            .Where(request =>
                siblingRequestIds.Contains(request.RequestId) &&
                request.RequestId != currentRequestId &&
                (request.ApprovalStatus == ApprovalRequestStatuses.Pending ||
                 request.ApprovalStatus == ApprovalRequestStatuses.Queued))
            .ToListAsync(cancellationToken);

        foreach (var sibling in siblings)
        {
            sibling.ApprovalStatus = ApprovalRequestStatuses.Cancelled;
            sibling.ApprovalActions.Add(new ApprovalAction
            {
                ActedBy = null,
                ActionType = ApprovalActionTypes.AutoCancelled,
                Comments = "Automatically cancelled by workflow resolution.",
                ActionDate = DateTime.UtcNow
            });
        }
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

    private static string Truncate(string value) =>
        value.Length <= 500 ? value : value[..500];
}
