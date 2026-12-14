using System.Diagnostics;
using System.Text;
using DocuTrack.Application.Security;
using DocuTrack.Application.Services;
using DocuTrack.Backend.Middleware;
using DocuTrack.Backend.Security;
using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Interfaces;
using DocuTrack.Infrastructure.Persistence;
using DocuTrack.Infrastructure.Security;
using DocuTrack.Shared.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DocuTrack.Backend.Configuration;

/// <summary>
/// Registers backend API controllers, validation error formatting, options, and OpenAPI documentation.
/// </summary>
public static class BackendServiceRegistration
{
    public static IServiceCollection AddBackendFoundation(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.AddOptions<StorageOptions>()
            .Bind(configuration.GetSection(StorageOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => DevelopmentStoragePathValidator.TryValidate(
                    options.RootPath,
                    out _,
                    out _),
                "Development Storage.RootPath must be the approved absolute, non-reparse-point location.")
            .ValidateOnStart();

        services.AddOptions<OpenApiDocumentationOptions>()
            .Bind(configuration.GetSection(OpenApiDocumentationOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<BackupOptions>()
            .Bind(configuration.GetSection(BackupOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                options => Encoding.UTF8.GetByteCount(options.SigningKey) >= 32,
                "JWT signing key must contain at least 32 UTF-8 bytes.")
            .ValidateOnStart();

        services.AddOptions<PasswordHasherOptions>()
            .Configure(options => options.IterationCount = PasswordHashingService.IterationCount);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearerOptions, jwtOptionsAccessor) =>
            {
                var jwtOptions = jwtOptionsAccessor.Value;
                bearerOptions.MapInboundClaims = false;
                bearerOptions.IncludeErrorDetails = environment.IsDevelopment();
                bearerOptions.TokenValidationParameters =
                    JwtTokenValidationParametersFactory.Create(jwtOptions);
            });

        services.AddAuthorization(options =>
        {
            AddRolePolicy(options, AuthorizationPolicyNames.SuperAdmin, RoleNames.SuperAdmin);
            AddRolePolicy(options, AuthorizationPolicyNames.DepartmentAdmin, RoleNames.DepartmentAdmin);
            AddRolePolicy(options, AuthorizationPolicyNames.DepartmentUser, RoleNames.DepartmentUser);
            AddRolePolicy(options, AuthorizationPolicyNames.Approver, RoleNames.Approver);
            AddRolePolicy(options, AuthorizationPolicyNames.RecordsManager, RoleNames.RecordsManager);
        });

        services.AddHttpContextAccessor();
        services.AddSingleton<IAuthorizationHandler, UserRoleAuthorizationHandler>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ISuperAdminBootstrapService, SuperAdminBootstrapService>();
        services.AddScoped<IDepartmentStore, DepartmentStore>();
        services.AddScoped<IDepartmentService, DepartmentService>();
        services.AddScoped<IUserStore, UserStore>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<ICategoryStore, CategoryStore>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IDashboardStore, DashboardStore>();
        services.AddScoped<IDashboardService, DashboardService>();
        services.AddScoped<IDocumentStore, DocumentStore>();
        services.AddScoped<IDocumentService, DocumentService>();
        services.AddScoped<IApprovalStore, ApprovalStore>();
        services.AddScoped<IApprovalService, ApprovalService>();
        services.AddScoped<IArchiveStore, ArchiveStore>();
        services.AddScoped<IArchiveService, ArchiveService>();
        services.AddScoped<IReportStore, ReportStore>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<IActivityQueryStore, ActivityQueryStore>();
        services.AddScoped<IFileStorage, Storage.LocalFileStorage>();
        services.AddScoped<IDatabaseBackupService, Storage.DatabaseBackupService>();
        services.AddScoped<IDepartmentAuthorizationGuard, AuthorizationGuards>();
        services.AddScoped<IRoleAssignmentGuard, AuthorizationGuards>();
        services.AddScoped<ISelfApprovalGuard, AuthorizationGuards>();
        services.AddScoped<IUserAdministrationGuard, AuthorizationGuards>();
        services.AddScoped<ICategoryAccessGuard, AuthorizationGuards>();

        if (environment.IsDevelopment())
        {
            services.AddSingleton<LoginAttemptTracker>();
            services.AddScoped<ILoginAttemptTracker>(
                provider => provider.GetRequiredService<LoginAttemptTracker>());
        }
        else
        {
            services.AddScoped<AuditLogLoginAttemptTracker>();
            services.AddScoped<ILoginAttemptTracker>(
                provider => provider.GetRequiredService<AuditLogLoginAttemptTracker>());
        }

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

    private static void AddRolePolicy(
        AuthorizationOptions options,
        string policyName,
        string roleName)
    {
        options.AddPolicy(
            policyName,
            policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(new UserRoleRequirement(roleName)));
    }
}
