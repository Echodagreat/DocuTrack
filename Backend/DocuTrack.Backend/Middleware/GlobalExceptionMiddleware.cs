using System.Diagnostics;
using System.Text.Json;
using DocuTrack.Domain.Exceptions;
using DocuTrack.Shared.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Backend.Middleware;

/// <summary>
/// Catches unhandled exceptions, logs structured diagnostics, and returns a consistent ApiErrorResponse.
/// </summary>
public sealed class GlobalExceptionMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Request {Method} {Path} was cancelled by the client. TraceId={TraceId}",
                context.Request.Method,
                context.Request.Path.Value,
                Activity.Current?.Id ?? context.TraceIdentifier);

            if (!context.Response.HasStarted)
            {
                context.Response.StatusCode = 499;
            }
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        var (statusCode, errorCode, clientMessage) = MapException(exception);

        if (statusCode >= 500)
        {
            _logger.LogError(
                exception,
                "Unhandled server exception on {Method} {Path}. StatusCode={StatusCode}, ErrorCode={ErrorCode}, TraceId={TraceId}",
                context.Request.Method,
                context.Request.Path.Value,
                statusCode,
                errorCode,
                traceId);
        }
        else
        {
            _logger.LogWarning(
                exception,
                "Handled request exception on {Method} {Path}. StatusCode={StatusCode}, ErrorCode={ErrorCode}, TraceId={TraceId}",
                context.Request.Method,
                context.Request.Path.Value,
                statusCode,
                errorCode,
                traceId);
        }

        if (context.Response.HasStarted)
        {
            return;
        }

        var response = new ApiErrorResponse
        {
            StatusCode = statusCode,
            ErrorCode = errorCode,
            Message = clientMessage,
            TraceId = traceId,
            TimestampUtc = DateTime.UtcNow
        };

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        if (exception is RateLimitExceededException rateLimitException)
        {
            context.Response.Headers.RetryAfter = rateLimitException.RetryAfterSeconds.ToString();
        }

        await JsonSerializer.SerializeAsync(context.Response.Body, response, JsonOptions);
    }

    private (int StatusCode, string ErrorCode, string Message) MapException(Exception exception)
    {
        return exception switch
        {
            AuthenticationFailedException or AccountAccessBlockedException => (
                StatusCodes.Status401Unauthorized,
                "AuthenticationFailed",
                "Invalid email or password."),
            RateLimitExceededException => (
                StatusCodes.Status429TooManyRequests,
                "TooManyRequests",
                "Too many failed login attempts. Please try again later."),
            DomainValidationException validationException => (
                StatusCodes.Status400BadRequest,
                "ValidationFailed",
                validationException.Message),
            ForbiddenAccessException forbiddenException => (
                StatusCodes.Status403Forbidden,
                "Forbidden",
                _environment.IsDevelopment()
                    ? forbiddenException.Message
                    : "You are not authorized to perform this operation."),
            ArgumentException argEx => (
                StatusCodes.Status400BadRequest,
                "InvalidArgument",
                _environment.IsDevelopment() ? argEx.Message : "The request contains invalid arguments."),
            UnauthorizedAccessException => (
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "You are not authorized to perform this operation."),
            KeyNotFoundException => (
                StatusCodes.Status404NotFound,
                "ResourceNotFound",
                "The requested resource was not found."),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "ConcurrencyConflict",
                "The record was modified by another operation. Please refresh and try again."),
            InvalidOperationException invEx => (
                StatusCodes.Status409Conflict,
                "OperationConflict",
                _environment.IsDevelopment() ? invEx.Message : "The operation is not valid in the current state."),
            SqlException => (
                StatusCodes.Status503ServiceUnavailable,
                "DatabaseUnavailable",
                "A database error occurred while processing the request."),
            _ => (
                StatusCodes.Status500InternalServerError,
                "InternalServerError",
                _environment.IsDevelopment()
                    ? $"An unexpected error occurred: {exception.Message}"
                    : "An unexpected internal error occurred.")
        };
    }
}
