namespace DocuTrack.Shared.Models;

/// <summary>
/// Standardized error payload returned by the DocuTrack API for validation, domain, and unexpected errors.
/// </summary>
public sealed class ApiErrorResponse
{
    public int StatusCode { get; init; }
    public string ErrorCode { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string? TraceId { get; init; }
    public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
    public IDictionary<string, string[]>? Errors { get; init; }
}
