using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DocuTrack.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for EF Core migrations targeting the approved isolated Development SQL Server catalog.
/// </summary>
public class DocuTrackDbContextFactory : IDesignTimeDbContextFactory<DocuTrackDbContext>
{
    public DocuTrackDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("DOCUTRACK_DESIGNTIME_CONNECTION");
        if (!DevelopmentDatabaseTargetValidator.TryValidate(connectionString, out var targetError))
        {
            throw new InvalidOperationException(
                "EF Core design-time database configuration is missing or unsafe. " +
                targetError +
                " Set DOCUTRACK_DESIGNTIME_CONNECTION explicitly.");
        }

        var optionsBuilder = new DbContextOptionsBuilder<DocuTrackDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsAssembly(typeof(DocuTrackDbContext).Assembly.FullName));

        return new DocuTrackDbContext(optionsBuilder.Options);
    }
}
