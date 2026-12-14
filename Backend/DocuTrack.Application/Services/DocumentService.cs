using DocuTrack.Application.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Domain.Interfaces;

namespace DocuTrack.Application.Services;

public sealed record DocumentSummary(
    int DocumentId,
    int DepartmentId,
    string DepartmentName,
    int CategoryId,
    string CategoryName,
    int CreatedBy,
    string CreatedByName,
    string Title,
    string? Description,
    string ReferenceNo,
    DateOnly DocumentDate,
    string Status,
    string VisibilityScope,
    bool OfflineAllowed,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int VersionCount,
    int? LatestVersionId,
    int? LatestVersionNumber,
    string? LatestVersionFileName,
    bool CanManage,
    bool CanArchive,
    bool CanSubmit);

public sealed record DocumentDetailResult(
    DocumentSummary Document,
    IReadOnlyList<DocumentVersion> Versions,
    IReadOnlyList<ApprovalRequest> ApprovalRequests,
    IReadOnlyList<ArchiveRecord> ArchiveRecords);

public sealed record DocumentFileResult(Stream Content, string FileName, string ContentType);

public sealed record CreateDocumentCommand(
    string Title,
    string? Description,
    string? ReferenceNo,
    DateOnly DocumentDate,
    int CategoryId,
    int? DepartmentId,
    string VisibilityScope,
    bool OfflineAllowed,
    string ChangeDescription);

public sealed record UpdateDocumentCommand(
    string Title,
    string? Description,
    string? ReferenceNo,
    DateOnly DocumentDate,
    int CategoryId,
    string VisibilityScope,
    bool OfflineAllowed);

public interface IDocumentService
{
    Task<IReadOnlyList<DocumentSummary>> ListAsync(
        CurrentUserContext actor,
        string? search,
        int? departmentId,
        int? categoryId,
        string? status,
        bool includeArchived,
        CancellationToken cancellationToken = default);

    Task<DocumentDetailResult> GetAsync(
        CurrentUserContext actor,
        int documentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Category>> ListCategoriesAsync(
        CurrentUserContext actor,
        int? departmentId,
        CancellationToken cancellationToken = default);

    Task<DocumentSummary> CreateAsync(
        CurrentUserContext actor,
        CreateDocumentCommand command,
        string fileName,
        Stream fileContent,
        CancellationToken cancellationToken = default);

    Task<DocumentSummary> UpdateAsync(
        CurrentUserContext actor,
        int documentId,
        UpdateDocumentCommand command,
        CancellationToken cancellationToken = default);

    Task<DocumentSummary> UploadVersionAsync(
        CurrentUserContext actor,
        int documentId,
        string fileName,
        Stream fileContent,
        string? changeDescription,
        CancellationToken cancellationToken = default);

    Task<DocumentFileResult> DownloadAsync(
        CurrentUserContext actor,
        int documentId,
        int versionId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Document use cases. Every read applies the approved visibility policy and
/// department isolation; every mutation is authorized and audited server-side.
/// </summary>
public sealed class DocumentService : IDocumentService
{
    private readonly IDocumentStore _store;
    private readonly IFileStorage _fileStorage;
    private readonly IActivityAuditStore _auditStore;
    private readonly IDepartmentAuthorizationGuard _guard;

    public DocumentService(
        IDocumentStore store,
        IFileStorage fileStorage,
        IActivityAuditStore auditStore,
        IDepartmentAuthorizationGuard guard)
    {
        _store = store;
        _fileStorage = fileStorage;
        _auditStore = auditStore;
        _guard = guard;
    }

    public async Task<IReadOnlyList<DocumentSummary>> ListAsync(
        CurrentUserContext actor,
        string? search,
        int? departmentId,
        int? categoryId,
        string? status,
        bool includeArchived,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            throw new ForbiddenAccessException("Your account is not active.");
        }

        int? scopedDepartmentId = null;
        if (!actor.IsSuperAdmin)
        {
            if (actor.DepartmentId is not int actorDepartmentId)
            {
                throw new ForbiddenAccessException("Your account has no department scope.");
            }

            if (departmentId is int requested && requested != actorDepartmentId)
            {
                throw new ForbiddenAccessException("Access to another department's documents is forbidden.");
            }

            await _guard.EnsureDepartmentReadAccessAsync(
                actor,
                actorDepartmentId,
                "document list",
                cancellationToken);
            scopedDepartmentId = actorDepartmentId;
        }
        else if (departmentId is int requestedDepartment)
        {
            scopedDepartmentId = requestedDepartment;
        }

        var entries = await _store.ListAsync(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            scopedDepartmentId,
            categoryId,
            string.IsNullOrWhiteSpace(status) ? null : status.Trim(),
            includeArchived,
            cancellationToken);

        return entries
            .Where(entry => CanRead(actor, entry.Document))
            .Select(entry => ToSummary(actor, entry))
            .ToArray();
    }

    public async Task<DocumentDetailResult> GetAsync(
        CurrentUserContext actor,
        int documentId,
        CancellationToken cancellationToken = default)
    {
        var entry = await _store.GetDetailAsync(documentId, cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");

        EnsureCanRead(actor, entry.Document);

        var summary = ToSummary(actor, new DocumentListEntry(
            entry.Document,
            entry.DepartmentName,
            entry.CategoryName,
            entry.CreatedByName,
            entry.Versions.Count,
            entry.Versions.FirstOrDefault()));

        return new DocumentDetailResult(
            summary,
            entry.Versions,
            entry.ApprovalRequests,
            entry.ArchiveRecords);
    }

    public async Task<IReadOnlyList<Category>> ListCategoriesAsync(
        CurrentUserContext actor,
        int? departmentId,
        CancellationToken cancellationToken = default)
    {
        if (!actor.IsActive)
        {
            throw new ForbiddenAccessException("Your account is not active.");
        }

        int targetDepartmentId;
        if (actor.IsSuperAdmin)
        {
            if (departmentId is not int requested)
            {
                return Array.Empty<Category>();
            }

            targetDepartmentId = requested;
        }
        else
        {
            targetDepartmentId = actor.DepartmentId
                ?? throw new ForbiddenAccessException("Your account has no department scope.");

            if (departmentId is int requested && requested != targetDepartmentId)
            {
                throw new ForbiddenAccessException("Access to another department's categories is forbidden.");
            }
        }

        return await _store.ListCategoriesAsync(targetDepartmentId, cancellationToken);
    }

    public async Task<DocumentSummary> CreateAsync(
        CurrentUserContext actor,
        CreateDocumentCommand command,
        string fileName,
        Stream fileContent,
        CancellationToken cancellationToken = default)
    {
        var targetDepartmentId = await EnsureOperationalActorAsync(actor, command.DepartmentId, cancellationToken);
        var department = await _store.GetDepartmentAsync(targetDepartmentId, cancellationToken)
            ?? throw new DomainValidationException("The selected department was not found.");
        if (!string.Equals(department.DepartmentStatus, DepartmentStatuses.Active, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainValidationException("The selected department is inactive.");
        }

        var title = NormalizeTitle(command.Title);
        var description = NormalizeDescription(command.Description);
        var visibility = NormalizeVisibility(command.VisibilityScope);
        var category = await _store.GetCategoryAsync(command.CategoryId, targetDepartmentId, cancellationToken)
            ?? throw new DomainValidationException("Select a category that belongs to the document's department.");

        var referenceNo = await NormalizeReferenceAsync(
            command.ReferenceNo,
            targetDepartmentId,
            null,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(fileName) || fileContent is null)
        {
            throw new DomainValidationException("A document file is required.");
        }

        var now = DateTime.UtcNow;
        var documentDate = command.DocumentDate == default
            ? DateOnly.FromDateTime(now)
            : command.DocumentDate;

        var folder = Guid.NewGuid().ToString("N");
        var stored = await _fileStorage.SaveAsync(
            targetDepartmentId,
            folder,
            fileName,
            fileContent,
            cancellationToken);

        try
        {
            var document = new Document
            {
                DepartmentId = targetDepartmentId,
                CategoryId = category.CategoryId,
                CreatedBy = actor.UserId,
                Title = title,
                Description = description,
                ReferenceNo = referenceNo,
                DocumentDate = documentDate,
                Status = DocumentStatuses.Draft,
                VisibilityScope = visibility,
                OfflineAllowed = command.OfflineAllowed,
                CreatedAt = now,
                UpdatedAt = now
            };

            var version = new DocumentVersion
            {
                UploadedBy = actor.UserId,
                VersionNumber = 1,
                FileName = stored.OriginalFileName,
                FilePath = stored.StorageKey,
                ChangeDescription = string.IsNullOrWhiteSpace(command.ChangeDescription)
                    ? "Initial version"
                    : Truncate(command.ChangeDescription.Trim(), 255),
                UploadedAt = now
            };

            await _store.AddAsync(document, version, cancellationToken);

            await _auditStore.WriteAsync(
                actor.UserId,
                ActivityTypes.DocumentCreated,
                $"Registered document {document.DocumentId} '{title}' ({referenceNo}) in department {targetDepartmentId}, visibility {visibility}.",
                cancellationToken);

            return await LoadSummaryAsync(actor, document.DocumentId, cancellationToken);
        }
        catch
        {
            await _fileStorage.DeleteAsync(stored.StorageKey, CancellationToken.None);
            throw;
        }
    }

    public async Task<DocumentSummary> UpdateAsync(
        CurrentUserContext actor,
        int documentId,
        UpdateDocumentCommand command,
        CancellationToken cancellationToken = default)
    {
        var document = await _store.GetForUpdateAsync(documentId, cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");

        EnsureCanManage(actor, document);

        if (document.Status is not (DocumentStatuses.Draft or DocumentStatuses.Rejected))
        {
            throw new DomainValidationException(
                "Only draft or rejected documents can be edited. Upload a new version to revise an approved document.");
        }

        var title = NormalizeTitle(command.Title);
        var description = NormalizeDescription(command.Description);
        var visibility = NormalizeVisibility(command.VisibilityScope);
        var category = await _store.GetCategoryAsync(
            command.CategoryId,
            document.DepartmentId,
            cancellationToken)
            ?? throw new DomainValidationException("Select a category that belongs to the document's department.");

        var referenceNo = await NormalizeReferenceAsync(
            command.ReferenceNo,
            document.DepartmentId,
            documentId,
            cancellationToken);

        document.Title = title;
        document.Description = description;
        document.ReferenceNo = referenceNo;
        document.DocumentDate = command.DocumentDate == default ? document.DocumentDate : command.DocumentDate;
        document.CategoryId = category.CategoryId;
        document.VisibilityScope = visibility;
        document.OfflineAllowed = command.OfflineAllowed;
        document.UpdatedAt = DateTime.UtcNow;

        await _store.SaveChangesAsync(cancellationToken);
        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.DocumentUpdated,
            $"Updated document {documentId} '{title}' ({referenceNo}), visibility {visibility}.",
            cancellationToken);

        return await LoadSummaryAsync(actor, documentId, cancellationToken);
    }

    public async Task<DocumentSummary> UploadVersionAsync(
        CurrentUserContext actor,
        int documentId,
        string fileName,
        Stream fileContent,
        string? changeDescription,
        CancellationToken cancellationToken = default)
    {
        var document = await _store.GetForUpdateAsync(documentId, cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");

        EnsureCanManage(actor, document);

        if (document.Status == DocumentStatuses.Archived)
        {
            throw new DomainValidationException("Archived documents cannot receive new versions.");
        }

        if (document.Status == DocumentStatuses.PendingApproval)
        {
            throw new DomainValidationException(
                "Withdraw the pending approval cycle before uploading a new version.");
        }

        if (string.IsNullOrWhiteSpace(fileName) || fileContent is null)
        {
            throw new DomainValidationException("A document file is required.");
        }

        var nextVersion = document.Versions.Count == 0
            ? 1
            : document.Versions.Max(version => version.VersionNumber) + 1;
        var folder = Guid.NewGuid().ToString("N");
        var stored = await _fileStorage.SaveAsync(
            document.DepartmentId,
            folder,
            fileName,
            fileContent,
            cancellationToken);

        var version = new DocumentVersion
        {
            DocumentId = documentId,
            UploadedBy = actor.UserId,
            VersionNumber = nextVersion,
            FileName = stored.OriginalFileName,
            FilePath = stored.StorageKey,
            ChangeDescription = string.IsNullOrWhiteSpace(changeDescription)
                ? $"Version {nextVersion}"
                : Truncate(changeDescription.Trim(), 255),
            UploadedAt = DateTime.UtcNow
        };

        if (document.Status is DocumentStatuses.Approved or DocumentStatuses.Rejected)
        {
            document.Status = DocumentStatuses.Draft;
            document.UpdatedAt = DateTime.UtcNow;
            await _store.SaveChangesAsync(cancellationToken);
        }

        await _store.AddVersionAsync(version, cancellationToken);
        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.DocumentVersionUploaded,
            $"Uploaded version {nextVersion} of document {documentId} '{document.Title}'.",
            cancellationToken);

        return await LoadSummaryAsync(actor, documentId, cancellationToken);
    }

    public async Task<DocumentFileResult> DownloadAsync(
        CurrentUserContext actor,
        int documentId,
        int versionId,
        CancellationToken cancellationToken = default)
    {
        var document = await _store.GetForUpdateAsync(documentId, cancellationToken)
            ?? throw new KeyNotFoundException("Document was not found.");

        EnsureCanRead(actor, document);

        var version = document.Versions.SingleOrDefault(item => item.VersionId == versionId)
            ?? throw new KeyNotFoundException("The requested document version was not found.");

        var stream = await _fileStorage.OpenReadAsync(version.FilePath, cancellationToken);

        await _auditStore.WriteAsync(
            actor.UserId,
            ActivityTypes.DocumentFileDownloaded,
            $"Downloaded document {documentId} version {version.VersionNumber}.",
            cancellationToken);

        return new DocumentFileResult(
            stream,
            version.FileName,
            GetContentType(version.FileName));
    }

    private async Task<int> EnsureOperationalActorAsync(
        CurrentUserContext actor,
        int? requestedDepartmentId,
        CancellationToken cancellationToken)
    {
        if (actor.IsSuperAdmin)
        {
            throw new ForbiddenAccessException(
                "Super Admin has governance access only and cannot register department documents.");
        }

        var departmentId = actor.DepartmentId
            ?? throw new ForbiddenAccessException("Your account has no department scope.");

        if (requestedDepartmentId is int requested && requested != departmentId)
        {
            throw new ForbiddenAccessException("You cannot register documents for another department.");
        }

        await _guard.EnsureDepartmentOperationalAccessAsync(
            actor,
            departmentId,
            "document registration",
            cancellationToken,
            RoleNames.DepartmentAdmin,
            RoleNames.DepartmentUser,
            RoleNames.Approver,
            RoleNames.RecordsManager);

        return departmentId;
    }

    private void EnsureCanRead(CurrentUserContext actor, Document document)
    {
        if (!CanRead(actor, document))
        {
            throw new ForbiddenAccessException(
                "You are not authorized to view this document under its visibility policy.");
        }
    }

    private static bool CanRead(CurrentUserContext actor, Document document)
    {
        if (!actor.IsActive)
        {
            return false;
        }

        if (actor.IsSuperAdmin)
        {
            return true;
        }

        if (actor.DepartmentId != document.DepartmentId ||
            !actor.HasAnyDepartmentRole(document.DepartmentId))
        {
            return false;
        }

        if (document.CreatedBy == actor.UserId)
        {
            return true;
        }

        if (actor.IsDepartmentAdmin || actor.IsRecordsManager)
        {
            return true;
        }

        // An assigned approver receives task-scoped access only.
        if (document.ApprovalRequests.Any(request => request.AssignedApprover == actor.UserId))
        {
            return true;
        }

        return string.Equals(document.VisibilityScope, DocumentVisibilities.Department, StringComparison.OrdinalIgnoreCase);
    }

    private void EnsureCanManage(CurrentUserContext actor, Document document)
    {
        if (!actor.IsActive)
        {
            throw new ForbiddenAccessException("Your account is not active.");
        }

        if (actor.IsSuperAdmin)
        {
            throw new ForbiddenAccessException(
                "Super Admin has read-only governance access to department documents.");
        }

        if (actor.DepartmentId != document.DepartmentId ||
            !actor.HasAnyDepartmentRole(document.DepartmentId))
        {
            throw new ForbiddenAccessException("Access to another department's document is forbidden.");
        }

        if (document.CreatedBy != actor.UserId && !actor.IsDepartmentAdmin)
        {
            throw new ForbiddenAccessException(
                "Only the document creator or a Department Admin can change this document.");
        }
    }

    private static DocumentSummary ToSummary(CurrentUserContext actor, DocumentListEntry entry)
    {
        var document = entry.Document;
        var latest = entry.LatestVersion ??
            document.Versions.OrderByDescending(version => version.VersionNumber).FirstOrDefault();

        var isManager = !actor.IsSuperAdmin &&
            actor.DepartmentId == document.DepartmentId &&
            (document.CreatedBy == actor.UserId || actor.IsDepartmentAdmin);

        var canManage = isManager &&
            document.Status is not (DocumentStatuses.Archived or DocumentStatuses.PendingApproval);

        var canSubmit = isManager &&
            document.Status is DocumentStatuses.Draft or DocumentStatuses.Rejected &&
            document.Versions.Count > 0;

        var canArchive = !actor.IsSuperAdmin &&
            actor.IsRecordsManager &&
            actor.DepartmentId == document.DepartmentId &&
            document.Status == DocumentStatuses.Approved;

        return new DocumentSummary(
            document.DocumentId,
            document.DepartmentId,
            entry.DepartmentName,
            document.CategoryId,
            entry.CategoryName,
            document.CreatedBy,
            entry.CreatedByName,
            document.Title,
            document.Description,
            document.ReferenceNo,
            document.DocumentDate,
            document.Status,
            document.VisibilityScope,
            document.OfflineAllowed,
            document.CreatedAt,
            document.UpdatedAt,
            entry.VersionCount,
            latest?.VersionId,
            latest?.VersionNumber,
            latest?.FileName,
            canManage,
            canArchive,
            canSubmit);
    }

    private async Task<DocumentSummary> LoadSummaryAsync(
        CurrentUserContext actor,
        int documentId,
        CancellationToken cancellationToken)
    {
        var detail = await _store.GetDetailAsync(documentId, cancellationToken)
            ?? throw new InvalidOperationException("The document could not be reloaded.");

        return ToSummary(actor, new DocumentListEntry(
            detail.Document,
            detail.DepartmentName,
            detail.CategoryName,
            detail.CreatedByName,
            detail.Versions.Count,
            detail.Versions.FirstOrDefault()));
    }

    private async Task<string> NormalizeReferenceAsync(
        string? referenceNo,
        int departmentId,
        int? excludeDocumentId,
        CancellationToken cancellationToken)
    {
        var value = referenceNo?.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            for (var attempt = 0; attempt < 5; attempt++)
            {
                value = $"DOC-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..24].ToUpperInvariant();
                if (!await _store.ReferenceExistsAsync(departmentId, value, excludeDocumentId, cancellationToken))
                {
                    return value;
                }
            }

            throw new DomainValidationException("Could not generate a unique document reference number.");
        }

        if (value.Length > 50)
        {
            throw new DomainValidationException("Reference number cannot exceed 50 characters.");
        }

        if (await _store.ReferenceExistsAsync(departmentId, value, excludeDocumentId, cancellationToken))
        {
            throw new DomainValidationException("A document with this reference number already exists in the department.");
        }

        return value;
    }

    private static string NormalizeTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainValidationException("Document title is required.");
        }

        var value = title.Trim();
        if (value.Length > 200)
        {
            throw new DomainValidationException("Document title cannot exceed 200 characters.");
        }

        return value;
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var value = description.Trim();
        return value.Length > 500 ? value[..500] : value;
    }

    private static string NormalizeVisibility(string? visibility)
    {
        if (!DocumentVisibilities.IsValid(visibility))
        {
            throw new DomainValidationException(
                "Visibility must be Private, Department, or ManagersOnly.");
        }

        return DocumentVisibilities.Normalize(visibility);
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];

    private static string GetContentType(string fileName)
    {
        return Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".txt" => "text/plain",
            ".csv" => "text/csv",
            _ => "application/octet-stream"
        };
    }
}
