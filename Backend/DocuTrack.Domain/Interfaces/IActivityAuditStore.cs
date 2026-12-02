namespace DocuTrack.Domain.Interfaces;

/// <summary>
/// Persistence boundary for appending immutable audit log records to ACTIVITY_LOGS.
/// </summary>
public interface IActivityAuditStore
{
    Task WriteAsync(
        int? userId,
        string activityType,
        string? activityDetails,
        CancellationToken cancellationToken = default);
}
