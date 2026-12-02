namespace DocuTrack.Shared.Models;

/// <summary>
/// Represents the health and database connectivity status returned by the /health endpoint.
/// </summary>
public sealed class HealthStatusResponse
{
    public string Status { get; init; } = string.Empty;
    public string Service { get; init; } = "DocuTrack.Backend";
    public string Environment { get; init; } = string.Empty;
    public string Database { get; init; } = string.Empty;
    public int? PendingMigrations { get; init; }
    public string? Details { get; init; }
    public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
}
