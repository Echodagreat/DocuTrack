using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Shared.Models.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// Records-management archive browsing and archival of approved documents.
/// </summary>
[ApiController]
[Authorize]
[Route("api/archive")]
public sealed class ArchiveController : ControllerBase
{
    private readonly IArchiveService _archiveService;

    public ArchiveController(IArchiveService archiveService)
    {
        _archiveService = archiveService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ArchiveRecordDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ArchiveRecordDto>>> List(
        [FromQuery] string? search,
        [FromQuery] int? departmentId,
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var records = await _archiveService.ListAsync(
            actor,
            search,
            departmentId,
            fromDate,
            toDate,
            cancellationToken);

        return Ok(records.Select(ToDto).ToArray());
    }

    [HttpPost]
    [ProducesResponseType(typeof(ArchiveRecordDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ArchiveRecordDto>> Archive(
        ArchiveDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var record = await _archiveService.ArchiveAsync(
            actor,
            new ArchiveCommand(
                request.DocumentId,
                request.VersionId,
                request.ArchiveReason,
                request.Remarks),
            cancellationToken);

        return CreatedAtAction(nameof(List), null, new ArchiveRecordDto
        {
            ArchiveId = record.ArchiveId,
            DocumentId = record.DocumentId,
            VersionId = record.VersionId,
            ArchivedBy = record.ArchivedBy.ToString(),
            ArchiveDate = record.ArchiveDate,
            ArchiveReason = record.ArchiveReason,
            Remarks = record.Remarks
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

    private static ArchiveRecordDto ToDto(DocuTrack.Domain.Interfaces.ArchiveListEntry entry) => new()
    {
        ArchiveId = entry.Record.ArchiveId,
        DocumentId = entry.Record.DocumentId,
        DocumentTitle = entry.Document?.Title ?? string.Empty,
        DepartmentName = entry.DepartmentName,
        CategoryName = entry.CategoryName,
        VersionId = entry.Record.VersionId,
        VersionNumber = entry.Version?.VersionNumber ?? 0,
        ArchivedBy = entry.Record.ArchivedBy.ToString(),
        ArchivedByName = entry.ArchivedByName,
        ArchiveDate = entry.Record.ArchiveDate,
        ArchiveReason = entry.Record.ArchiveReason,
        Remarks = entry.Record.Remarks
    };
}
