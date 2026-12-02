using System.Diagnostics;

namespace DocuTrack.Backend.Middleware;

/// <summary>
/// Logs structured HTTP request metadata and elapsed execution time without recording sensitive headers or bodies.
/// </summary>
public sealed class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();
            var statusCode = context.Response.StatusCode;

            if (statusCode >= 500)
            {
                _logger.LogError(
                    "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs}ms (TraceId={TraceId})",
                    context.Request.Method,
                    context.Request.Path.Value,
                    statusCode,
                    stopwatch.ElapsedMilliseconds,
                    traceId);
            }
            else if (statusCode >= 400)
            {
                _logger.LogWarning(
                    "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs}ms (TraceId={TraceId})",
                    context.Request.Method,
                    context.Request.Path.Value,
                    statusCode,
                    stopwatch.ElapsedMilliseconds,
                    traceId);
            }
            else
            {
                _logger.LogInformation(
                    "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs}ms (TraceId={TraceId})",
                    context.Request.Method,
                    context.Request.Path.Value,
                    statusCode,
                    stopwatch.ElapsedMilliseconds,
                    traceId);
            }
        }
    }
}
