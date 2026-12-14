using DocuTrack.Domain.Entities;

namespace DocuTrack.Domain.Interfaces;

public sealed record ReportColumn(string Header, double Width);

public sealed record ReportQueryResult(
    IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    IReadOnlyList<KeyValuePair<string, string>> Summary);

public sealed record ReportFilter(
    string ReportKey,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int? DepartmentId,
    int? CategoryId,
    string? Search);

/// <summary>
/// Read-only query boundary for database-backed reports.
/// </summary>
public interface IReportStore
{
    Task<ReportQueryResult> RunAsync(
        ReportFilter filter,
        int? scopedDepartmentId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Read-only query boundary for audit log screens and the user activity report.
/// </summary>
public interface IActivityQueryStore
{
    Task<IReadOnlyList<ActivityLog>> ListAsync(
        string? search,
        string? activityType,
        DateTime? fromUtc,
        DateTime? toUtc,
        int? departmentId,
        int take,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Server-side document file storage. The returned key is the value persisted in
/// DOCUMENT_VERSIONS.file_path; it is never a desktop path.
/// </summary>
public sealed record StoredFile(string StorageKey, string OriginalFileName, long SizeBytes);

public interface IFileStorage
{
    Task<StoredFile> SaveAsync(
        int departmentId,
        string documentFolder,
        string originalFileName,
        Stream content,
        CancellationToken cancellationToken = default);

    Task<Stream> OpenReadAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task<long> GetSizeAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);
}

public sealed record BackupInfo(
    string FileName,
    long SizeBytes,
    DateTime CreatedAtUtc);

public sealed record RestoreVerificationInfo(
    string TargetDatabase,
    bool Succeeded,
    int TableCount,
    int UserCount,
    int DocumentCount,
    string Message);

public interface IDatabaseBackupService
{
    Task<BackupInfo> CreateBackupAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BackupInfo>> ListBackupsAsync(CancellationToken cancellationToken = default);

    Task<RestoreVerificationInfo> VerifyLatestRestoreAsync(
        CancellationToken cancellationToken = default);
}
