using System.Diagnostics;
using DocuTrack.Shared.Models;
using Microsoft.AspNetCore.Mvc;

namespace DocuTrack.Backend.Configuration;

/// <summary>
/// Registers backend API controllers, validation error formatting, options, and OpenAPI documentation.
/// </summary>
public static class BackendServiceRegistration
{
    public static IServiceCollection AddBackendFoundation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<OpenApiDocumentationOptions>()
            .Bind(configuration.GetSection(OpenApiDocumentationOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddControllers()
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var errors = context.ModelState
                        .Where(entry => entry.Value?.Errors.Count > 0)
                        .ToDictionary(
                            entry => entry.Key,
                            entry => entry.Value!.Errors
                                .Select(err => string.IsNullOrWhiteSpace(err.ErrorMessage)
                                    ? "Invalid value."
                                    : err.ErrorMessage)
                                .ToArray());

                    var payload = new ApiErrorResponse
                    {
                        StatusCode = StatusCodes.Status400BadRequest,
                        ErrorCode = "ValidationFailed",
                        Message = "One or more validation errors occurred.",
                        TraceId = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier,
                        TimestampUtc = DateTime.UtcNow,
                        Errors = errors
                    };

                    return new BadRequestObjectResult(payload);
                };
            });

        var openApiOptions = configuration
            .GetSection(OpenApiDocumentationOptions.SectionName)
            .Get<OpenApiDocumentationOptions>() ?? new OpenApiDocumentationOptions();

        services.AddOpenApi(openApiOptions.Version, options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = openApiOptions.Title;
                document.Info.Version = openApiOptions.Version;
                document.Info.Description =
                    "Centralized Document and Records Management System API for DocuTrack Desktop.";
                return Task.CompletedTask;
            });
        });

        return services;
    }
}
