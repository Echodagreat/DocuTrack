using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class DocumentVersionConfiguration : IEntityTypeConfiguration<DocumentVersion>
{
    public void Configure(EntityTypeBuilder<DocumentVersion> builder)
    {
        builder.ToTable("DOCUMENT_VERSIONS", t =>
        {
            t.HasCheckConstraint(
                "CK_DV_version_positive",
                "[version_number] >= 1");
        });

        builder.HasKey(v => v.VersionId)
            .HasName("PK_DOCUMENT_VERSIONS");

        builder.HasAlternateKey(v => new { v.VersionId, v.DocumentId })
            .HasName("UQ_DV_ver_doc");

        builder.Property(v => v.VersionId)
            .HasColumnName("version_id")
            .ValueGeneratedOnAdd();

        builder.Property(v => v.DocumentId)
            .HasColumnName("document_id")
            .IsRequired();

        builder.Property(v => v.UploadedBy)
            .HasColumnName("uploaded_by")
            .IsRequired();

        builder.Property(v => v.VersionNumber)
            .HasColumnName("version_number")
            .IsRequired();

        builder.Property(v => v.FileName)
            .HasColumnName("file_name")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(v => v.FilePath)
            .HasColumnName("file_path")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(v => v.ChangeDescription)
            .HasColumnName("change_description")
            .HasMaxLength(500)
            .IsRequired(false);

        builder.Property(v => v.UploadedAt)
            .HasColumnName("uploaded_at")
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.HasOne(v => v.Document)
            .WithMany(d => d.Versions)
            .HasForeignKey(v => v.DocumentId)
            .HasConstraintName("FK_DV_DOCUMENTS")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(v => v.UploadedByUser)
            .WithMany(u => u.UploadedVersions)
            .HasForeignKey(v => v.UploadedBy)
            .HasConstraintName("FK_DV_USERS_uploaded_by")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(v => new { v.DocumentId, v.VersionNumber })
            .IsUnique()
            .IsDescending(false, true)
            .HasDatabaseName("UQ_DV_document_version");

        builder.HasIndex(v => new { v.DocumentId, v.UploadedAt })
            .IsDescending(false, true)
            .HasDatabaseName("IX_DV_document_uploaded");

        builder.HasIndex(v => v.UploadedBy)
            .HasDatabaseName("IX_DV_uploaded_by");
    }
}
