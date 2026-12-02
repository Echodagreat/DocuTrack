using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class UserRoleAssignmentConfiguration : IEntityTypeConfiguration<UserRoleAssignment>
{
    public void Configure(EntityTypeBuilder<UserRoleAssignment> builder)
    {
        builder.ToTable("USER_ROLE_ASSIGNMENTS");

        builder.HasKey(a => a.AssignmentId)
            .HasName("PK_USER_ROLE_ASSIGNMENTS");

        builder.Property(a => a.AssignmentId)
            .HasColumnName("assignment_id")
            .ValueGeneratedOnAdd();

        builder.Property(a => a.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(a => a.RoleId)
            .HasColumnName("role_id")
            .IsRequired();

        builder.Property(a => a.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired(false);

        builder.Property(a => a.AssignedBy)
            .HasColumnName("assigned_by")
            .IsRequired(false);

        builder.Property(a => a.AssignedAt)
            .HasColumnName("assigned_at")
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.HasOne(a => a.User)
            .WithMany(u => u.RoleAssignments)
            .HasForeignKey(a => a.UserId)
            .HasConstraintName("FK_URA_USERS_user")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Role)
            .WithMany(r => r.UserRoleAssignments)
            .HasForeignKey(a => a.RoleId)
            .HasConstraintName("FK_URA_ROLES_role")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Department)
            .WithMany(d => d.UserRoleAssignments)
            .HasForeignKey(a => a.DepartmentId)
            .HasConstraintName("FK_URA_DEPARTMENTS")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.AssignedByUser)
            .WithMany(u => u.AssignedRoleAssignments)
            .HasForeignKey(a => a.AssignedBy)
            .HasConstraintName("FK_URA_USERS_assigned_by")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.UserId, a.RoleId })
            .IsUnique()
            .HasDatabaseName("UX_URA_system_role")
            .HasFilter("[department_id] IS NULL");

        builder.HasIndex(a => new { a.UserId, a.RoleId, a.DepartmentId })
            .IsUnique()
            .HasDatabaseName("UX_URA_department_role")
            .HasFilter("[department_id] IS NOT NULL");

        builder.HasIndex(a => a.UserId)
            .HasDatabaseName("IX_URA_user_id");

        builder.HasIndex(a => new { a.DepartmentId, a.RoleId })
            .HasDatabaseName("IX_URA_department_role");

        builder.HasIndex(a => a.AssignedBy)
            .HasDatabaseName("IX_URA_assigned_by");
    }
}
