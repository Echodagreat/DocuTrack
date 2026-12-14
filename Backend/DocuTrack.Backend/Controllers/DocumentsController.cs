using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Middleware;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Shared.Models.Approvals;
using DocuTrack.Shared.Models.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// Document registration, versions, secure downloads, and metadata editing.
/// Every authorization and visibility decision is made by the service layer.
/// </summary>
[ApiController]
[Authorize]
[Route("api/documents")]
public sealed class DocumentsController : ControllerBase
{
    private readonly IDocumentService _documentService;
    private readonly IApprovalService _approvalService;

    public DocumentsController(
        IDocumentService documentService,
        IApprovalService approvalService)
    {
        _documentService = documentService;
        _approvalService = approvalService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<DocumentDto>>> List(
        [FromQuery] string? search,
        [FromQuery] int? departmentId,
        [FromQuery] int? categoryId,
        [FromQuery] string? status,
        [FromQuery] bool includeArchived,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var documents = await _documentService.ListAsync(
            actor,
            search,
            departmentId,
            categoryId,
            status,
            includeArchived,
            cancellationToken);

        return Ok(documents.Select(ToDto).ToArray());
    }

    [HttpGet("{documentId:int}")]
    [ProducesResponseType(typeof(DocumentDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentDetailDto>> Get(
        int documentId,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var detail = await _documentService.GetAsync(actor, documentId, cancellationToken);
        return Ok(ToDetailDto(detail));
    }

    [HttpPost]
    [RequestSizeLimit(52_428_800)]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DocumentDto>> Create(
        [FromForm] CreateDocumentRequest request,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new DomainValidationException("Select a document file to upload.");
        }

        var actor = GetCurrentUserContext();
        await using var stream = file.OpenReadStream();
        var created = await _documentService.CreateAsync(
            actor,
            new CreateDocumentCommand(
                request.Title,
                request.Description,
                request.ReferenceNo,
                request.DocumentDate,
                request.CategoryId,
                request.DepartmentId,
                request.VisibilityScope,
                request.OfflineAllowed,
                request.ChangeDescription ?? "Initial version"),
            file.FileName,
            stream,
            cancellationToken);

        return CreatedAtAction(nameof(Get), new { documentId = created.DocumentId }, ToDto(created));
    }

    [HttpPut("{documentId:int}")]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentDto>> Update(
        int documentId,
        UpdateDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var updated = await _documentService.UpdateAsync(
            actor,
            documentId,
            new UpdateDocumentCommand(
                request.Title,
                request.Description,
                request.ReferenceNo,
                request.DocumentDate,
                request.CategoryId,
                request.VisibilityScope,
                request.OfflineAllowed),
            cancellationToken);

        return Ok(ToDto(updated));
    }

    [HttpPost("{documentId:int}/versions")]
    [RequestSizeLimit(52_428_800)]
    [ProducesResponseType(typeof(DocumentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<DocumentDto>> UploadVersion(
        int documentId,
        [FromForm] UploadVersionRequest request,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new DomainValidationException("Select a document file to upload.");
        }

        var actor = GetCurrentUserContext();
        await using var stream = file.OpenReadStream();
        var updated = await _documentService.UploadVersionAsync(
            actor,
            documentId,
            file.FileName,
            stream,
            request.ChangeDescription,
            cancellationToken);

        return Ok(ToDto(updated));
    }

    [HttpGet("{documentId:int}/versions/{versionId:int}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(
        int documentId,
        int versionId,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var result = await _documentService.DownloadAsync(actor, documentId, versionId, cancellationToken);
        return File(result.Content, result.ContentType, result.FileName);
    }

    [HttpPost("{documentId:int}/submit-approval")]
    [ProducesResponseType(typeof(IReadOnlyList<ApprovalInboxItemDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<ApprovalInboxItemDto>>> SubmitForApproval(
        int documentId,
        [FromBody] SubmitApprovalRequest? request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        var requests = await _approvalService.SubmitAsync(
            actor,
            documentId,
            request?.VersionId,
            cancellationToken);

        return CreatedAtAction(
            nameof(Get),
            new { documentId },
            requests.Select(request => ToInboxDto(request, actor)).ToArray());
    }

    [HttpPost("{documentId:int}/withdraw-approval")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> WithdrawApproval(
        int documentId,
        [FromBody] WithdrawApprovalRequest? request,
        CancellationToken cancellationToken)
    {
        var actor = GetCurrentUserContext();
        await _approvalService.WithdrawAsync(actor, documentId, request?.Reason, cancellationToken);
        return NoContent();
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

    private static DocumentDto ToDto(DocumentSummary summary) => new()
    {
        DocumentId = summary.DocumentId,
        DepartmentId = summary.DepartmentId,
        DepartmentName = summary.DepartmentName,
        CategoryId = summary.CategoryId,
        CategoryName = summary.CategoryName,
        CreatedBy = summary.CreatedBy,
        CreatedByName = summary.CreatedByName,
        Title = summary.Title,
        Description = summary.Description,
        ReferenceNo = summary.ReferenceNo,
        DocumentDate = summary.DocumentDate,
        Status = summary.Status,
        VisibilityScope = summary.VisibilityScope,
        OfflineAllowed = summary.OfflineAllowed,
        CreatedAt = summary.CreatedAt,
        UpdatedAt = summary.UpdatedAt,
        VersionCount = summary.VersionCount,
        LatestVersionId = summary.LatestVersionId,
        LatestVersionNumber = summary.LatestVersionNumber,
        LatestVersionFileName = summary.LatestVersionFileName,
        CanManage = summary.CanManage,
        CanArchive = summary.CanArchive,
        CanSubmit = summary.CanSubmit
    };

    private static DocumentDetailDto ToDetailDto(DocumentDetailResult detail) => new()
    {
        Document = ToDto(detail.Document),
        Versions = detail.Versions
            .OrderByDescending(version => version.VersionNumber)
            .Select(version => new DocumentVersionDto
            {
                VersionId = version.VersionId,
                DocumentId = version.DocumentId,
                VersionNumber = version.VersionNumber,
                FileName = version.FileName,
                ChangeDescription = version.ChangeDescription,
                UploadedBy = version.UploadedBy,
                UploadedByName = version.UploadedByUser?.FullName ?? string.Empty,
                UploadedAt = version.UploadedAt,
                FileSizeBytes = 0
            })
            .ToArray(),
        ApprovalHistory = detail.ApprovalRequests
            .OrderByDescending(request => request.SubmissionDate)
            .Select(request => new ApprovalHistoryDto
            {
                RequestId = request.RequestId,
                VersionId = request.VersionId,
                VersionNumber = request.Version?.VersionNumber ?? 0,
                AssignedApprover = request.AssignedApprover,
                AssignedApproverName = request.AssignedApproverUser?.FullName ?? string.Empty,
                SubmittedBy = request.SubmittedBy,
                SubmittedByName = request.SubmittedByUser?.FullName ?? string.Empty,
                SubmissionDate = request.SubmissionDate,
                ApprovalStatus = request.ApprovalStatus,
                WorkflowMode = request.WorkflowMode,
                LatestComment = request.ApprovalActions
                    .OrderByDescending(action => action.ActionDate)
                    .Select(action => action.Comments)
                    .FirstOrDefault(comment => !string.IsNullOrWhiteSpace(comment)),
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
            })
            .ToArray(),
        ArchiveRecords = detail.ArchiveRecords
            .OrderByDescending(record => record.ArchiveDate)
            .Select(record => new ArchiveRecordDto
            {
                ArchiveId = record.ArchiveId,
                DocumentId = record.DocumentId,
                VersionId = record.VersionId,
                VersionNumber = record.Version?.VersionNumber ?? 0,
                ArchivedBy = record.ArchivedBy.ToString(),
                ArchivedByName = record.ArchivedByUser?.FullName ?? string.Empty,
                ArchiveDate = record.ArchiveDate,
                ArchiveReason = record.ArchiveReason,
                Remarks = record.Remarks
            })
            .ToArray()
    };

    internal static ApprovalInboxItemDto ToInboxDto(
        ApprovalRequest request,
        CurrentUserContext? actor = null) => new()
    {
        RequestId = request.RequestId,
        DocumentId = request.DocumentId,
        DocumentTitle = request.Document?.Title ?? string.Empty,
        ReferenceNo = request.Document?.ReferenceNo ?? string.Empty,
        VersionId = request.VersionId,
        VersionNumber = request.Version?.VersionNumber ?? 0,
        FileName = request.Version?.FileName ?? string.Empty,
        DepartmentId = request.Document?.DepartmentId ?? 0,
        DepartmentName = request.Document?.Department?.DepartmentName ?? string.Empty,
        WorkflowMode = request.WorkflowMode,
        ApprovalStatus = request.ApprovalStatus,
        SubmissionDate = request.SubmissionDate,
        SubmittedBy = request.SubmittedBy,
        SubmittedByName = request.SubmittedByUser?.FullName ?? string.Empty,
        AssignedApprover = request.AssignedApprover,
        AssignedApproverName = request.AssignedApproverUser?.FullName ?? string.Empty,
        DocumentStatus = request.Document?.Status ?? string.Empty,
        VisibilityScope = request.Document?.VisibilityScope ?? DocumentVisibilities.Private,
        LatestComment = request.ApprovalActions
            .OrderByDescending(action => action.ActionDate)
            .Select(action => action.Comments)
            .FirstOrDefault(comment => !string.IsNullOrWhiteSpace(comment)),
        CanDecide = actor is not null &&
            !actor.IsSuperAdmin &&
            request.AssignedApprover == actor.UserId &&
            string.Equals(
                request.ApprovalStatus,
                ApprovalRequestStatuses.Pending,
                StringComparison.OrdinalIgnoreCase)
    };
}
