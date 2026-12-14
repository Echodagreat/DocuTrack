using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("DOCUMENTS", t =>
        {
            t.HasCheckConstraint(
                "CK_DOCUMENTS_status",
                "[status] IN (N'Draft', N'PendingApproval', N'Approved', N'Rejected', N'Archived')");
            t.HasCheckConstraint(
                "CK_DOCUMENTS_visibility_scope",
                "[visibility_scope] IN (N'Private', N'Department', N'ManagersOnly')");
        });

        builder.HasKey(d => d.DocumentId)
            .HasName("PK_DOCUMENTS");

        builder.Property(d => d.DocumentId)
            .HasColumnName("document_id")
            .ValueGeneratedOnAdd();

        builder.Property(d => d.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(d => d.CategoryId)
            .HasColumnName("category_id")
            .IsRequired();

        builder.Property(d => d.CreatedBy)
            .HasColumnName("created_by")
            .IsRequired();

        builder.Property(d => d.Title)
            .HasColumnName("title")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(d => d.Description)
            .HasColumnName("description")
            .HasMaxLength(500)
            .IsRequired(false);

        builder.Property(d => d.ReferenceNo)
            .HasColumnName("reference_no")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(d => d.DocumentDate)
            .HasColumnName("document_date")
            .HasColumnType("date")
            .IsRequired();

        builder.Property(d => d.Status)
            .HasColumnName("status")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(d => d.VisibilityScope)
            .HasColumnName("visibility_scope")
            .HasMaxLength(20)
            .HasDefaultValue("Private")
            .IsRequired();

        builder.Property(d => d.OfflineAllowed)
            .HasColumnName("offline_allowed")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(d => d.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(d => d.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.HasOne(d => d.Department)
            .WithMany(dept => dept.Documents)
            .HasForeignKey(d => d.DepartmentId)
            .HasConstraintName("FK_DOCUMENTS_DEPARTMENTS")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.Category)
            .WithMany(c => c.Documents)
            .HasPrincipalKey(c => new { c.CategoryId, c.DepartmentId })
            .HasForeignKey(d => new { d.CategoryId, d.DepartmentId })
            .HasConstraintName("FK_DOCUMENTS_CATEGORIES_dept")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.CreatedByUser)
            .WithMany(u => u.CreatedDocuments)
            .HasForeignKey(d => d.CreatedBy)
            .HasConstraintName("FK_DOCUMENTS_USERS_created_by")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.DepartmentId, d.ReferenceNo })
            .IsUnique()
            .HasDatabaseName("UQ_DOCUMENTS_dept_reference_no");

        builder.HasIndex(d => new { d.DepartmentId, d.Status, d.DocumentDate })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_DOCUMENTS_dept_status_date");

        builder.HasIndex(d => new { d.DepartmentId, d.CategoryId })
            .HasDatabaseName("IX_DOCUMENTS_dept_category");

        builder.HasIndex(d => new { d.DepartmentId, d.Title })
            .HasDatabaseName("IX_DOCUMENTS_dept_title");

        builder.HasIndex(d => d.CreatedBy)
            .HasDatabaseName("IX_DOCUMENTS_created_by");
    }
}
