using DocuTrack.Application.Security;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;
using DocuTrack.Shared.Models.Activity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// Read-only activity log access. Super Admin sees system-wide audit records;
/// Department Admins see only their own department.
/// </summary>
[ApiController]
[Authorize]
[Route("api/activity")]
public sealed class ActivityController : ControllerBase
{
    private readonly IActivityQueryStore _store;

    public ActivityController(IActivityQueryStore store)
    {
        _store = store;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ActivityLogDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ActivityLogDto>>> List(
        [FromQuery] string? search,
        [FromQuery] string? activityType,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int take,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        if (!actor.IsSuperAdmin && !actor.IsDepartmentAdmin)
        {
            throw new ForbiddenAccessException(
                "Activity logs are available to Super Admins and Department Admins.");
        }

        int? departmentId = actor.IsSuperAdmin ? null : actor.DepartmentId;
        var logs = await _store.ListAsync(
            search,
            activityType,
            fromUtc,
            toUtc,
            departmentId,
            take <= 0 ? 250 : take,
            cancellationToken);

        return Ok(logs.Select(log => new ActivityLogDto
        {
            LogId = log.LogId,
            UserId = log.UserId,
            UserName = log.User?.FullName,
            ActivityType = log.ActivityType,
            ActivityDetails = log.ActivityDetails,
            ActivityDate = log.ActivityDate
        }).ToArray());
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
}
