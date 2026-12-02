using DocuTrack.Backend.Configuration;
using DocuTrack.Backend.Middleware;
using DocuTrack.Infrastructure;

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
builder.Services.AddBackendFoundation(builder.Configuration);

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

app.MapControllers();

app.Run();
