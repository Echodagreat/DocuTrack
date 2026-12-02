using DocuTrack.Infrastructure.Persistence;
using DocuTrack.Shared.Models;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Controllers;

/// <summary>
/// Provides system health and SQL Server connectivity diagnostics.
/// </summary>
[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    private readonly IDatabaseConnectivityChecker _databaseChecker;
    private readonly IHostEnvironment _environment;

    public HealthController(
        IDatabaseConnectivityChecker databaseChecker,
        IHostEnvironment environment)
    {
        _databaseChecker = databaseChecker;
        _environment = environment;
    }

    [HttpGet]
    [ProducesResponseType(typeof(HealthStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HealthStatusResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetHealth(CancellationToken cancellationToken)
    {
        var dbStatus = await _databaseChecker.CheckAsync(cancellationToken);

        var isHealthy = dbStatus.IsConnected && dbStatus.PendingMigrationsCount == 0;
        var statusLabel = !dbStatus.IsConnected
            ? "Unhealthy"
            : dbStatus.PendingMigrationsCount > 0
                ? "Degraded"
                : "Healthy";

        var response = new HealthStatusResponse
        {
            Status = statusLabel,
            Service = "DocuTrack.Backend",
            Environment = _environment.EnvironmentName,
            Database = dbStatus.IsConnected ? "Connected" : "Disconnected",
            PendingMigrations = dbStatus.PendingMigrationsCount,
            Details = dbStatus.FailureSummary ?? (dbStatus.PendingMigrationsCount > 0
                ? "Database has pending EF Core migrations."
                : "Database connection and schema are ready."),
            TimestampUtc = DateTime.UtcNow
        };

        return isHealthy
            ? Ok(response)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, response);
    }
}
