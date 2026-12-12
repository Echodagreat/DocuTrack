using DocuTrack.Domain.Constants;
using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("ROLES", t =>
        {
            t.HasCheckConstraint(
                "CK_ROLES_approved_name_scope",
                "(CONVERT(varbinary(100), [role_name]) = CONVERT(varbinary(100), N'Super Admin') " +
                "AND CONVERT(varbinary(60), [role_scope]) = CONVERT(varbinary(60), N'System')) OR " +
                "(CONVERT(varbinary(100), [role_name]) = CONVERT(varbinary(100), N'Department Admin') " +
                "AND CONVERT(varbinary(60), [role_scope]) = CONVERT(varbinary(60), N'Department')) OR " +
                "(CONVERT(varbinary(100), [role_name]) = CONVERT(varbinary(100), N'Department User') " +
                "AND CONVERT(varbinary(60), [role_scope]) = CONVERT(varbinary(60), N'Department')) OR " +
                "(CONVERT(varbinary(100), [role_name]) = CONVERT(varbinary(100), N'Approver') " +
                "AND CONVERT(varbinary(60), [role_scope]) = CONVERT(varbinary(60), N'Department')) OR " +
                "(CONVERT(varbinary(100), [role_name]) = CONVERT(varbinary(100), N'Records Manager') " +
                "AND CONVERT(varbinary(60), [role_scope]) = CONVERT(varbinary(60), N'Department'))");
            t.HasCheckConstraint(
                "CK_ROLES_role_scope",
                "[role_scope] IN (N'System', N'Department')");
        });

        builder.HasKey(r => r.RoleId)
            .HasName("PK_ROLES");

        builder.HasAlternateKey(r => new { r.RoleId, r.RoleScope })
            .HasName("UQ_ROLES_role_scope");

        builder.Property(r => r.RoleId)
            .HasColumnName("role_id")
            .ValueGeneratedOnAdd();

        builder.Property(r => r.RoleName)
            .HasColumnName("role_name")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(r => r.RoleScope)
            .HasColumnName("role_scope")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(r => r.Description)
            .HasColumnName("description")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.HasIndex(r => r.RoleName)
            .IsUnique()
            .HasDatabaseName("UQ_ROLES_role_name");

        builder.HasData(
            new Role
            {
                RoleId = 1,
                RoleName = RoleNames.SuperAdmin,
                RoleScope = RoleScopes.System,
                Description = "System-wide authority over departments, cross-department users/roles, and system monitoring."
            },
            new Role
            {
                RoleId = 2,
                RoleName = RoleNames.DepartmentAdmin,
                RoleScope = RoleScopes.Department,
                Description = "Department-scoped administration of users, department roles, categories, routing rules, and records."
            },
            new Role
            {
                RoleId = 3,
                RoleName = RoleNames.DepartmentUser,
                RoleScope = RoleScopes.Department,
                Description = "Department-scoped document registration, metadata updates, version uploads, and approval submission."
            },
            new Role
            {
                RoleId = 4,
                RoleName = RoleNames.Approver,
                RoleScope = RoleScopes.Department,
                Description = "Department-scoped review and approval/rejection of assigned document approval requests."
            },
            new Role
            {
                RoleId = 5,
                RoleName = RoleNames.RecordsManager,
                RoleScope = RoleScopes.Department,
                Description = "Department-scoped records custodian authorized to archive approved documents and retrieve archived records."
            });
    }
}
