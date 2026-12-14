using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Shared.Models.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// Database-backed report generation. Results are permission-scoped by the
/// service layer; Super Admin receives system-wide figures.
/// </summary>
[ApiController]
[Authorize]
[Route("api/reports")]
public sealed class ReportsController : ControllerBase
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ReportDefinitionDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<ReportDefinitionDto>> List()
    {
        var actor = GetCurrentUserContext();
        return Ok(_reportService.ListDefinitions(actor).Select(definition => new ReportDefinitionDto
        {
            Key = definition.Key,
            Title = definition.Title,
            Description = definition.Description,
            SupportsDateRange = definition.SupportsDateRange,
            SupportsCategory = definition.SupportsCategory
        }).ToArray());
    }

    [HttpGet("{reportKey}")]
    [ProducesResponseType(typeof(ReportResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ReportResultDto>> Run(
        string reportKey,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int? departmentId,
        [FromQuery] int? categoryId,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var result = await _reportService.RunAsync(
            actor,
            reportKey,
            fromDate,
            toDate,
            departmentId,
            categoryId,
            search,
            cancellationToken);

        return Ok(new ReportResultDto
        {
            ReportKey = result.ReportKey,
            Title = result.Title,
            Description = result.Description,
            GeneratedAtUtc = result.GeneratedAtUtc,
            ScopeLabel = result.ScopeLabel,
            Filters = result.Filters,
            Columns = result.Columns
                .Select(column => new ReportColumnDto
                {
                    Header = column.Header,
                    Width = column.Width
                })
                .ToArray(),
            Rows = result.Rows
                .Select(row => new ReportRowDto { Cells = row })
                .ToArray(),
            Summary = result.Summary
                .Select(item => new ReportSummaryItemDto
                {
                    Label = item.Key,
                    Value = item.Value
                })
                .ToArray(),
            RowCount = result.Rows.Count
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
