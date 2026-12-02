using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("CATEGORIES");

        builder.HasKey(c => c.CategoryId)
            .HasName("PK_CATEGORIES");

        builder.HasAlternateKey(c => new { c.CategoryId, c.DepartmentId })
            .HasName("UQ_CATEGORIES_cat_dept");

        builder.Property(c => c.CategoryId)
            .HasColumnName("category_id")
            .ValueGeneratedOnAdd();

        builder.Property(c => c.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(c => c.CategoryName)
            .HasColumnName("category_name")
            .HasMaxLength(70)
            .IsRequired();

        builder.Property(c => c.Description)
            .HasColumnName("description")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(c => c.CreatedBy)
            .HasColumnName("created_by")
            .IsRequired();

        builder.HasOne(c => c.Department)
            .WithMany(d => d.Categories)
            .HasForeignKey(c => c.DepartmentId)
            .HasConstraintName("FK_CATEGORIES_DEPARTMENTS")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.CreatedByUser)
            .WithMany(u => u.CreatedCategories)
            .HasForeignKey(c => c.CreatedBy)
            .HasConstraintName("FK_CATEGORIES_USERS_created_by")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.DepartmentId, c.CategoryName })
            .IsUnique()
            .HasDatabaseName("UQ_CATEGORIES_dept_name");

        builder.HasIndex(c => c.DepartmentId)
            .HasDatabaseName("IX_CATEGORIES_department_id");

        builder.HasIndex(c => c.CreatedBy)
            .HasDatabaseName("IX_CATEGORIES_created_by");
    }
}
