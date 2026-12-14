using DocuTrack.Domain.Entities;

namespace DocuTrack.Domain.Interfaces;

public sealed record ArchiveListEntry(
    ArchiveRecord Record,
    Document Document,
    DocumentVersion Version,
    string DepartmentName,
    string CategoryName,
    string ArchivedByName);

/// <summary>
/// Persistence boundary for archived document records and atomic archive operations.
/// </summary>
public interface IArchiveStore
{
    Task<IReadOnlyList<ArchiveListEntry>> ListAsync(
        string? search,
        int? departmentId,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken cancellationToken = default);

    Task<Document?> GetDocumentForArchiveAsync(
        int documentId,
        CancellationToken cancellationToken = default);

    Task ArchiveAsync(
        Document document,
        int versionId,
        ArchiveRecord archiveRecord,
        int actorUserId,
        string auditDetails,
        CancellationToken cancellationToken = default);
}
