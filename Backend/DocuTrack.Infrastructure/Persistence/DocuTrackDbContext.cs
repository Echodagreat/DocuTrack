using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DocuTrack.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context for the DocuTrack SQL Server database.
/// </summary>
public class DocuTrackDbContext : DbContext
{
    public DocuTrackDbContext(DbContextOptions<DocuTrackDbContext> options)
        : base(options)
    {
    }

    public DbSet<Department> Departments => Set<Department>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRoleAssignment> UserRoleAssignments => Set<UserRoleAssignment>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ApprovalRoutingRule> ApprovalRoutingRules => Set<ApprovalRoutingRule>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();
    public DbSet<ApprovalRequest> ApprovalRequests => Set<ApprovalRequest>();
    public DbSet<ApprovalAction> ApprovalActions => Set<ApprovalAction>();
    public DbSet<ArchiveRecord> ArchiveRecords => Set<ArchiveRecord>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DocuTrackDbContext).Assembly);
    }
}
