namespace DocuTrack.Domain.Interfaces;

/// <summary>
/// Persistence boundary for audit events and access-token revocation records.
/// </summary>
public interface IActivityAuditStore
{
    Task WriteAsync(
        int? userId,
        string activityType,
        string? activityDetails,
        CancellationToken cancellationToken = default);

    Task RevokeTokenAsync(
        int userId,
        string tokenId,
        CancellationToken cancellationToken = default);

    Task<bool> IsTokenRevokedAsync(
        int userId,
        string tokenId,
        CancellationToken cancellationToken = default);
}
