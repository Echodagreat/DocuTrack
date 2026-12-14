using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Shared.Models.Approvals;
using DocuTrack.Shared.Models.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// Approver inbox, decisions, and approval routing administration.
/// Always requires the server-side Approver role and exact assignment.
/// </summary>
[ApiController]
[Authorize]
[Route("api/approvals")]
public sealed class ApprovalsController : ControllerBase
{
    private readonly IApprovalService _approvalService;

    public ApprovalsController(IApprovalService approvalService)
    {
        _approvalService = approvalService;
    }

    [HttpGet("inbox")]
    [ProducesResponseType(typeof(IReadOnlyList<ApprovalInboxItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ApprovalInboxItemDto>>> Inbox(
        [FromQuery] bool includeCompleted,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var requests = await _approvalService.ListInboxAsync(actor, includeCompleted, cancellationToken);
        return Ok(requests.Select(request => DocumentsController.ToInboxDto(request, actor)).ToArray());
    }

    [HttpGet("{requestId:int}")]
    [ProducesResponseType(typeof(ApprovalRequestDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApprovalRequestDetailDto>> Get(
        int requestId,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var request = await _approvalService.GetAsync(actor, requestId, cancellationToken);

        return Ok(new ApprovalRequestDetailDto
        {
            Request = DocumentsController.ToInboxDto(request, actor),
            DocumentDescription = request.Document?.Description ?? string.Empty,
            DocumentDate = request.Document?.DocumentDate ?? default,
            DocumentCreatedByName = request.Document?.CreatedByUser?.FullName ?? string.Empty,
            Actions = request.ApprovalActions
                .OrderBy(action => action.ActionDate)
                .Select(action => new ApprovalActionDto
                {
                    ActionId = action.ActionId,
                    ActedBy = action.ActedBy,
                    ActedByName = action.ActedByUser?.FullName,
                    ActionType = action.ActionType,
                    Comments = action.Comments,
                    ActionDate = action.ActionDate
                })
                .ToArray()
        });
    }

    [HttpPost("{requestId:int}/decision")]
    [ProducesResponseType(typeof(ApprovalInboxItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApprovalInboxItemDto>> Decide(
        int requestId,
        ApprovalDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var decided = await _approvalService.DecideAsync(
            actor,
            requestId,
            request.Decision,
            request.Comments,
            cancellationToken);

        return Ok(DocumentsController.ToInboxDto(decided, actor));
    }

    [HttpGet("rules")]
    [ProducesResponseType(typeof(IReadOnlyList<ApprovalRoutingRuleDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ApprovalRoutingRuleDto>>> ListRules(
        [FromQuery] int? categoryId,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var rules = await _approvalService.ListRulesAsync(actor, categoryId, cancellationToken);
        return Ok(rules.Select(ToDto).ToArray());
    }

    [HttpPost("rules")]
    [ProducesResponseType(typeof(ApprovalRoutingRuleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ApprovalRoutingRuleDto>> CreateRule(
        CreateRoutingRuleRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var rule = await _approvalService.CreateRuleAsync(
            actor,
            new RoutingRuleCommand(
                request.CategoryId,
                request.ApproverUserId,
                request.RuleType,
                request.IsActive),
            cancellationToken);

        return CreatedAtAction(nameof(ListRules), new { categoryId = rule.Rule.CategoryId }, ToDto(rule));
    }

    [HttpPut("rules/{ruleId:int}")]
    [ProducesResponseType(typeof(ApprovalRoutingRuleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApprovalRoutingRuleDto>> UpdateRule(
        int ruleId,
        UpdateRoutingRuleRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var rule = await _approvalService.UpdateRuleAsync(
            actor,
            ruleId,
            new RoutingRuleCommand(
                request.CategoryId,
                request.ApproverUserId,
                request.RuleType,
                request.IsActive),
            cancellationToken);

        return Ok(ToDto(rule));
    }

    [HttpDelete("rules/{ruleId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteRule(
        int ruleId,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        await _approvalService.DeleteRuleAsync(actor, ruleId, cancellationToken);
        return NoContent();
    }

    [HttpGet("eligible-approvers")]
    [ProducesResponseType(typeof(IReadOnlyList<EligibleApproverDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<EligibleApproverDto>>> EligibleApprovers(
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var approvers = await _approvalService.ListEligibleApproversAsync(actor, cancellationToken);
        return Ok(approvers.Select(ToDto).ToArray());
    }

    private CurrentUserContext GetCurrentUserContext()
    {
        if (HttpContext.Items.TryGetValue(CurrentUserContextMiddleware.ContextItemKey, out var value) &&
            value is CurrentUserContext user)
        {
            return user;
        }

        throw new AuthenticationFailedException();
    }

    private static ApprovalRoutingRuleDto ToDto(DocuTrack.Domain.Interfaces.ApprovalRoutingRuleEntry entry) => new()
    {
        RuleId = entry.Rule.RuleId,
        DepartmentId = entry.Rule.DepartmentId,
        CategoryId = entry.Rule.CategoryId,
        CategoryName = entry.CategoryName,
        ApproverUserId = entry.Rule.ApproverUserId,
        ApproverName = entry.ApproverName,
        RuleType = entry.Rule.RuleType,
        IsActive = entry.Rule.IsActive,
        CreatedAt = entry.Rule.CreatedAt
    };

    private static EligibleApproverDto ToDto(User user) => new()
    {
        UserId = user.UserId,
        FullName = user.FullName,
        Email = user.Email,
        DepartmentId = user.DepartmentId ?? 0,
        DepartmentName = user.Department?.DepartmentName ?? string.Empty
    };
}
