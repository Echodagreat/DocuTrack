using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DocuTrack.Infrastructure.Persistence;

public interface IDatabaseConnectivityChecker
{
    Task<DatabaseConnectivityStatus> CheckAsync(CancellationToken cancellationToken = default);
}

public sealed record DatabaseConnectivityStatus(
    bool IsConnected,
    int? PendingMigrationsCount,
    string? FailureSummary);

/// <summary>
/// Verifies live SQL Server connectivity and EF Core migration state for health checks.
/// </summary>
public sealed class DatabaseConnectivityChecker : IDatabaseConnectivityChecker
{
    private readonly DocuTrackDbContext _dbContext;
    private readonly ILogger<DatabaseConnectivityChecker> _logger;

    public DatabaseConnectivityChecker(
        DocuTrackDbContext dbContext,
        ILogger<DatabaseConnectivityChecker> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<DatabaseConnectivityStatus> CheckAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await _dbContext.Database.CanConnectAsync(cancellationToken);
            if (!canConnect)
            {
                _logger.LogWarning("Database health check failed: SQL Server connection could not be opened.");
                return new DatabaseConnectivityStatus(false, null, "Unable to connect to SQL Server database.");
            }

            // Execute a lightweight query and check pending EF Core migrations.
            _ = await _dbContext.Roles.AsNoTracking().CountAsync(cancellationToken);
            var pendingMigrations = await _dbContext.Database.GetPendingMigrationsAsync(cancellationToken);
            var pendingCount = pendingMigrations.Count();
            if (pendingCount > 0)
            {
                _logger.LogWarning(
                    "Database health check found {PendingMigrationCount} pending migration(s).",
                    pendingCount);
            }

            return new DatabaseConnectivityStatus(true, pendingCount, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database health check encountered an exception.");
            return new DatabaseConnectivityStatus(false, null, "Database connectivity check failed.");
        }
    }
}
