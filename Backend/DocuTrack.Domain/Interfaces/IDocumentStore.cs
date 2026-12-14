using DocuTrack.Domain.Entities;

namespace DocuTrack.Domain.Interfaces;

public sealed record DocumentListEntry(
    Document Document,
    string DepartmentName,
    string CategoryName,
    string CreatedByName,
    int VersionCount,
    DocumentVersion? LatestVersion);

public sealed record DocumentDetailEntry(
    Document Document,
    string DepartmentName,
    string CategoryName,
    string CreatedByName,
    IReadOnlyList<DocumentVersion> Versions,
    IReadOnlyList<ApprovalRequest> ApprovalRequests,
    IReadOnlyList<ArchiveRecord> ArchiveRecords);

/// <summary>
/// Persistence boundary for document metadata, versions, and server-side file keys.
/// </summary>
public interface IDocumentStore
{
    Task<IReadOnlyList<DocumentListEntry>> ListAsync(
        string? search,
        int? departmentId,
        int? categoryId,
        string? status,
        bool includeArchived,
        CancellationToken cancellationToken = default);

    Task<DocumentDetailEntry?> GetDetailAsync(
        int documentId,
        CancellationToken cancellationToken = default);

    Task<Document?> GetForUpdateAsync(
        int documentId,
        CancellationToken cancellationToken = default);

    Task<Category?> GetCategoryAsync(
        int categoryId,
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<Department?> GetDepartmentAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Category>> ListCategoriesAsync(
        int departmentId,
        CancellationToken cancellationToken = default);

    Task<bool> ReferenceExistsAsync(
        int departmentId,
        string referenceNo,
        int? excludeDocumentId,
        CancellationToken cancellationToken = default);

    Task<DocumentVersion?> GetVersionAsync(
        int versionId,
        int documentId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Document document,
        DocumentVersion firstVersion,
        CancellationToken cancellationToken = default);

    Task AddVersionAsync(
        DocumentVersion version,
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
