using System.Security.Cryptography;
using System.Text;
using DocuTrack.Domain.Entities;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

public sealed class ActivityAuditStore : IActivityAuditStore
{
    private const string TokenRevocationPrefix = "jti-sha256:";
    private readonly DocuTrackDbContext _dbContext;

    public ActivityAuditStore(DocuTrackDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task WriteAsync(
        int? userId,
        string activityType,
        string? activityDetails,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(activityType);
        if (activityType.Length > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(activityType), "Activity type cannot exceed 100 characters.");
        }

        _dbContext.ActivityLogs.Add(new ActivityLog
        {
            UserId = userId,
            ActivityType = activityType,
            ActivityDetails = activityDetails is { Length: > 500 } ? activityDetails[..500] : activityDetails,
            ActivityDate = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task RevokeTokenAsync(
        int userId,
        string tokenId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenId);
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tokenId)));
        return WriteAsync(
            userId,
            ActivityTypes.TokenRevoked,
            $"{TokenRevocationPrefix}{tokenHash}",
            cancellationToken);
    }

    public async Task<bool> IsTokenRevokedAsync(
        int userId,
        string tokenId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenId);
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tokenId)));
        var details = $"{TokenRevocationPrefix}{tokenHash}";

        return await _dbContext.ActivityLogs
            .AsNoTracking()
            .AnyAsync(entry =>
                entry.UserId == userId &&
                entry.ActivityType == ActivityTypes.TokenRevoked &&
                entry.ActivityDetails == details,
                cancellationToken);
    }

}
