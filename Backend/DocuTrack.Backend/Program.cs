using DocuTrack.Backend.Configuration;
using DocuTrack.Backend.Middleware;
using DocuTrack.Application.Services;
using DocuTrack.Infrastructure;
using DocuTrack.Infrastructure.Security;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
if (builder.Environment.IsDevelopment())
{
    builder.Logging.AddSimpleConsole(options =>
    {
        options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
        options.UseUtcTimestamp = true;
        options.IncludeScopes = true;
    });
}
else
{
    builder.Logging.AddJsonConsole(options =>
    {
        options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
        options.UseUtcTimestamp = true;
        options.IncludeScopes = true;
    });
}

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddBackendFoundation(builder.Configuration, builder.Environment);

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();

var openApiOptions = builder.Configuration
    .GetSection(OpenApiDocumentationOptions.SectionName)
    .Get<OpenApiDocumentationOptions>() ?? new OpenApiDocumentationOptions();

if (app.Environment.IsDevelopment() || openApiOptions.Enabled)
{
    app.MapOpenApi($"/openapi/{openApiOptions.Version}.json");
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseMiddleware<CurrentUserContextMiddleware>();
app.UseAuthorization();

app.MapControllers();

if (app.Environment.IsDevelopment())
{
    _ = app.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
    var runtimeConnectionString = builder.Configuration.GetConnectionString(
        DependencyInjection.ConnectionStringName);

    await using var scope = app.Services.CreateAsyncScope();
    var bootstrapService = scope.ServiceProvider.GetRequiredService<ISuperAdminBootstrapService>();
    var bootstrapResult = await bootstrapService.BootstrapDevelopmentSuperAdminAsync(
        isDevelopment: true,
        fullName: builder.Configuration["BootstrapSuperAdmin:FullName"],
        email: builder.Configuration["BootstrapSuperAdmin:Email"],
        password: builder.Configuration["BootstrapSuperAdmin:Password"],
        runtimeConnectionString: runtimeConnectionString);

    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
        .CreateLogger("SuperAdminBootstrap");
    logger.LogInformation("Development Super Admin bootstrap: {Result}", bootstrapResult.Message);
}

app.Run();
