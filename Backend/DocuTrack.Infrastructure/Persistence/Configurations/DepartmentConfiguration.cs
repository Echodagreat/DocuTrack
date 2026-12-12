using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("DEPARTMENTS", t =>
        {
            t.HasCheckConstraint(
                "CK_DEPARTMENTS_positive_id",
                "[department_id] > 0");
            t.HasCheckConstraint(
                "CK_DEPARTMENTS_status",
                "[department_status] IN (N'Active', N'Inactive')");
        });

        builder.HasKey(d => d.DepartmentId)
            .HasName("PK_DEPARTMENTS");

        builder.Property(d => d.DepartmentId)
            .HasColumnName("department_id")
            .ValueGeneratedOnAdd();

        builder.Property(d => d.DepartmentName)
            .HasColumnName("department_name")
            .HasMaxLength(70)
            .IsRequired();

        builder.Property(d => d.Description)
            .HasColumnName("description")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(d => d.DepartmentStatus)
            .HasColumnName("department_status")
            .HasMaxLength(20)
            .IsRequired();

        builder.HasIndex(d => d.DepartmentName)
            .IsUnique()
            .HasDatabaseName("UQ_DEPARTMENTS_department_name");
    }
}
