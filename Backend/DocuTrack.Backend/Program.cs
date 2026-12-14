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

var resetDevelopmentSuperAdmin = args.Any(argument =>
    string.Equals(argument, "--reset-development-super-admin-password", StringComparison.Ordinal));

if (resetDevelopmentSuperAdmin)
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "The Development Super Admin password reset command is unavailable outside Development.");
    }

    var resetConnectionString = builder.Configuration.GetConnectionString(
        DependencyInjection.ConnectionStringName);
    var temporaryPassword = DevelopmentPasswordGenerator.Generate();

    await using var resetScope = app.Services.CreateAsyncScope();
    var resetService = resetScope.ServiceProvider.GetRequiredService<ISuperAdminBootstrapService>();
    await resetService.ResetDevelopmentSuperAdminPasswordAsync(
        isDevelopment: true,
        newPassword: temporaryPassword,
        runtimeConnectionString: resetConnectionString);

    // This one-time CLI output is the user delivery channel. Never send the
    // generated credential to ILogger or store it in source/configuration.
    Console.WriteLine("Development Super Admin password reset succeeded.");
    Console.WriteLine("Temporary password (shown once): " + temporaryPassword);
    return;
}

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
