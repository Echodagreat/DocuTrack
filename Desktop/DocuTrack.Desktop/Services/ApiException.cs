namespace DocuTrack.Desktop.Services;

/// <summary>
/// Carries the backend's ApiErrorResponse details to the UI in a display-ready form.
/// </summary>
public sealed class ApiException : Exception
{
    public ApiException(
        string message,
        int statusCode = 0,
        string? errorCode = null,
        IDictionary<string, string[]>? errors = null,
        bool isConnectionFailure = false)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode ?? string.Empty;
        Errors = errors;
        IsConnectionFailure = isConnectionFailure;
    }

    public int StatusCode { get; }

    public string ErrorCode { get; }

    public IDictionary<string, string[]>? Errors { get; }

    public bool IsConnectionFailure { get; }

    public bool IsUnauthorized => StatusCode == 401;
}
