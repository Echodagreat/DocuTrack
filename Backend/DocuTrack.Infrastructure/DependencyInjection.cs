using DocuTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DocuTrack.Infrastructure;

/// <summary>
/// Registers Entity Framework Core persistence and infrastructure services.
/// </summary>
public static class DependencyInjection
{
    public const string ConnectionStringName = "DocuTrackConnection";

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{ConnectionStringName}' is not configured. " +
                "Configure it via environment variables, user secrets, or environment-specific appsettings.");
        }

        services.AddDbContext<DocuTrackDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.MigrationsAssembly(typeof(DocuTrackDbContext).Assembly.FullName);
                sqlOptions.CommandTimeout(30);
            });
        });

        services.AddScoped<IDatabaseConnectivityChecker, DatabaseConnectivityChecker>();

        return services;
    }
}
