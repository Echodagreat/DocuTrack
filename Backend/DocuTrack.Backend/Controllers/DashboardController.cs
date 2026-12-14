using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Shared.Models.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// Database-backed dashboard totals. Super Admin receives system-wide figures;
/// department accounts receive their own department's figures only.
/// </summary>
[ApiController]
[Authorize]
[Route("api/dashboard")]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(DashboardSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var summary = await _dashboardService.GetSummaryAsync(actor, cancellationToken);

        return Ok(new DashboardSummaryDto
        {
            IsSystemWide = summary.IsSystemWide,
            DepartmentId = summary.DepartmentId,
            DepartmentName = summary.DepartmentName,
            TotalDepartments = summary.TotalDepartments,
            ActiveDepartments = summary.ActiveDepartments,
            TotalUsers = summary.TotalUsers,
            ActiveUsers = summary.ActiveUsers,
            TotalDocuments = summary.TotalDocuments,
            PendingApprovals = summary.PendingApprovals,
            ArchivedRecords = summary.ArchivedRecords,
            MyDocuments = summary.MyDocuments,
            MyPendingApprovals = summary.MyPendingApprovals,
            DocumentsByStatus = summary.DocumentsByStatus,
            DocumentsByCategory = summary.DocumentsByCategory,
            MonthlyDocuments = summary.MonthlyDocuments
        });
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
