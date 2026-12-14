using DocuTrack.Application.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Services;

public sealed record ArchiveCommand(
    int DocumentId,
    int? VersionId,
    string ArchiveReason,
    string? Remarks);

public interface IArchiveService
{
    Task<IReadOnlyList<ArchiveListEntry>> ListAsync(
        CurrentUserContext actor,
        string? search,
        int? departmentId,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken cancellationToken = default);

    Task<ArchiveRecord> ArchiveAsync(
        CurrentUserContext actor,
        ArchiveCommand command,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Records-management use cases. Only an active Records Manager in the
/// document's own department may archive, and only an approved document.
/// </summary>
public sealed class ArchiveService : IArchiveService
{
    private readonly IArchiveStore _store;
    private readonly IActivityAuditStore _auditStore;
    private readonly IDepartmentAuthorizationGuard _guard;

    public ArchiveService(
        IArchiveStore store,
        IActivityAuditStore auditStore,
        IDepartmentAuthorizationGuard guard)
    {
        _store = store;
        _auditStore = auditStore;
        _guard = guard;
    }

    public async Task<IReadOnlyList<ArchiveListEntry>> ListAsync(
        CurrentUserContext actor,
        string? search,
        int? departmentId,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (!actor.IsSuperAdmin && !actor.IsDepartmentAdmin && !actor.IsRecordsManager)
        {
            throw new ForbiddenAccessException(
                "Archive browsing is available to Records Managers and Department Admins only.");
        }

        int? scopedDepartmentId;
        if (actor.IsSuperAdmin)
        {
            scopedDepartmentId = departmentId;
        }
        else
        {
            if (actor.DepartmentId is not int actorDepartmentId)
            {
                throw new ForbiddenAccessException("Your account has no department scope.");
            }

            if (departmentId is int requested && requested != actorDepartmentId)
            {
                throw new ForbiddenAccessException("Access to another department's archive is forbidden.");
            }

            await _guard.EnsureDepartmentReadAccessAsync(
                actor,
                actorDepartmentId,
                "archive records",
                cancellationToken);
            scopedDepartmentId = actorDepartmentId;
        }

        return await _store.ListAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            scopedDepartmentId,
            fromDate,
            toDate,
            cancellationToken);
    }

    public async Task<ArchiveRecord> ArchiveAsync(
        CurrentUserContext actor,
        ArchiveCommand command,
        CancellationToken cancellationToken = default)
    {
        var reason = NormalizeReason(command.ArchiveReason);
        var remarks = NormalizeRemarks(command.Remarks);

        var document = await _store.GetDocumentForArchiveAsync(command.DocumentId, cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");

        await _guard.EnsureCanManageRecordAsync(actor, document, cancellationToken);

        if (document.Status == DocumentStatuses.Archived)
        {
            throw new DomainValidationException("This document is already archived.");
        }

        if (document.Status != DocumentStatuses.Approved)
        {
            throw new DomainValidationException("Only an approved document can be archived.");
        }

        var version = command.VersionId is int versionId
            ? document.Versions.SingleOrDefault(item => item.VersionId == versionId)
            : document.Versions.OrderByDescending(item => item.VersionNumber).FirstOrDefault();

        if (version is null)
        {
            throw new DomainValidationException("The selected document version was not found.");
        }

        var record = new ArchiveRecord
        {
            DocumentId = document.DocumentId,
            VersionId = version.VersionId,
            ArchivedBy = actor.UserId,
            ArchiveDate = DateTime.UtcNow,
            ArchiveReason = reason,
            Remarks = remarks
        };

        await _store.ArchiveAsync(
            document,
            version.VersionId,
            record,
            actor.UserId,
            $"Archived document {document.DocumentId} '{document.Title}' version {version.VersionNumber}. Reason: {reason}.",
            cancellationToken);

        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.DocumentArchived,
            $"Document {document.DocumentId} was archived with reason '{reason}'. Retained version {version.VersionNumber}.",
            cancellationToken);

        return record;
    }

    private static string NormalizeReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainValidationException("An archive reason is required.");
        }

        var value = reason.Trim();
        if (value.Length > 255)
        {
            throw new DomainValidationException("Archive reason cannot exceed 255 characters.");
        }

        return value;
    }

    private static string? NormalizeRemarks(string? remarks)
    {
        if (string.IsNullOrWhiteSpace(remarks))
        {
            return null;
        }

        var value = remarks.Trim();
        if (value.Length > 500)
        {
            throw new DomainValidationException("Archive remarks cannot exceed 500 characters.");
        }

        return value;
    }
}
