using DocuTrack.Application.Security;
using DocuTrack.Infrastructure.Persistence;
using DocuTrack.Infrastructure.Security;
using DocuTrack.Domain.Interfaces;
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
        if (!DevelopmentDatabaseTargetValidator.TryValidate(connectionString, out var targetError))
        {
            throw new InvalidOperationException(
                $"Unsafe or missing {ConnectionStringName} configuration. {targetError}");
        }

        services.AddDbContext<DocuTrackDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sqlOptions =>
            {
                sqlOptions.MigrationsAssembly(typeof(DocuTrackDbContext).Assembly.FullName);
                sqlOptions.CommandTimeout(30);
            });
        });

        services.AddSingleton<IDevelopmentDatabaseTargetValidator, DevelopmentDatabaseTargetValidator>();
        services.AddScoped<IDatabaseConnectivityChecker, DatabaseConnectivityChecker>();
        services.AddScoped<IUserAuthStore, UserAuthStore>();
        services.AddScoped<IActivityAuditStore, ActivityAuditStore>();
        services.AddScoped<IPasswordHashingService, PasswordHashingService>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        return services;
    }
}
