using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class ArchiveRecordConfiguration : IEntityTypeConfiguration<ArchiveRecord>
{
    public void Configure(EntityTypeBuilder<ArchiveRecord> builder)
    {
        builder.ToTable("ARCHIVE_RECORDS");

        builder.HasKey(a => a.ArchiveId)
            .HasName("PK_ARCHIVE_RECORDS");

        builder.Property(a => a.ArchiveId)
            .HasColumnName("archive_id")
            .ValueGeneratedOnAdd();

        builder.Property(a => a.DocumentId)
            .HasColumnName("document_id")
            .IsRequired();

        builder.Property(a => a.VersionId)
            .HasColumnName("version_id")
            .IsRequired();

        builder.Property(a => a.ArchivedBy)
            .HasColumnName("archived_by")
            .IsRequired();

        builder.Property(a => a.ArchiveDate)
            .HasColumnName("archive_date")
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(a => a.ArchiveReason)
            .HasColumnName("archive_reason")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(a => a.Remarks)
            .HasColumnName("remarks")
            .HasMaxLength(500)
            .IsRequired(false);

        builder.HasOne(a => a.Document)
            .WithMany(d => d.ArchiveRecords)
            .HasForeignKey(a => a.DocumentId)
            .HasConstraintName("FK_AR_DOCUMENTS")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Version)
            .WithMany(v => v.ArchiveRecords)
            .HasPrincipalKey(v => new { v.VersionId, v.DocumentId })
            .HasForeignKey(a => new { a.VersionId, a.DocumentId })
            .HasConstraintName("FK_AR_DV_doc")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.ArchivedByUser)
            .WithMany(u => u.ArchivedRecords)
            .HasForeignKey(a => a.ArchivedBy)
            .HasConstraintName("FK_AR_USERS_archived_by")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.DocumentId, a.ArchiveDate })
            .IsDescending(false, true)
            .HasDatabaseName("IX_AR_document_date");

        builder.HasIndex(a => a.ArchivedBy)
            .HasDatabaseName("IX_AR_archived_by");
    }
}
