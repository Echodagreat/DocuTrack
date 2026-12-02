using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DocuTrack.Infrastructure.Persistence;

/// <summary>
/// Design-time factory for EF Core migrations targeting the local development SQL Server DocuTrack database.
/// </summary>
public class DocuTrackDbContextFactory : IDesignTimeDbContextFactory<DocuTrackDbContext>
{
    public DocuTrackDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("DOCUTRACK_DESIGNTIME_CONNECTION")
            ?? "Server=localhost;Database=DocuTrack;Trusted_Connection=True;TrustServerCertificate=True;";

        var optionsBuilder = new DbContextOptionsBuilder<DocuTrackDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
            sql.MigrationsAssembly(typeof(DocuTrackDbContext).Assembly.FullName));

        return new DocuTrackDbContext(optionsBuilder.Options);
    }
}
