using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class ApprovalRequestConfiguration : IEntityTypeConfiguration<ApprovalRequest>
{
    public void Configure(EntityTypeBuilder<ApprovalRequest> builder)
    {
        builder.ToTable("APPROVAL_REQUESTS", t =>
        {
            t.HasCheckConstraint(
                "CK_ARQ_approval_status",
                "[approval_status] IN (N'Pending', N'Queued', N'Approved', N'Rejected', N'Cancelled')");

            t.HasCheckConstraint(
                "CK_ARQ_workflow_mode",
                "[workflow_mode] IN (N'PrimaryBackup', N'ParallelAny', N'ParallelAll', N'Sequential')");
        });

        builder.HasKey(r => r.RequestId)
            .HasName("PK_APPROVAL_REQUESTS");

        builder.Property(r => r.RequestId)
            .HasColumnName("request_id")
            .ValueGeneratedOnAdd();

        builder.Property(r => r.DocumentId)
            .HasColumnName("document_id")
            .IsRequired();

        builder.Property(r => r.VersionId)
            .HasColumnName("version_id")
            .IsRequired();

        builder.Property(r => r.SubmittedBy)
            .HasColumnName("submitted_by")
            .IsRequired();

        builder.Property(r => r.AssignedApprover)
            .HasColumnName("assigned_approver")
            .IsRequired();

        builder.Property(r => r.SubmissionDate)
            .HasColumnName("submission_date")
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.Property(r => r.ApprovalStatus)
            .HasColumnName("approval_status")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(r => r.WorkflowMode)
            .HasColumnName("workflow_mode")
            .HasMaxLength(30)
            .IsRequired();

        builder.HasOne(r => r.Document)
            .WithMany(d => d.ApprovalRequests)
            .HasForeignKey(r => r.DocumentId)
            .HasConstraintName("FK_ARQ_DOCUMENTS")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Version)
            .WithMany(v => v.ApprovalRequests)
            .HasPrincipalKey(v => new { v.VersionId, v.DocumentId })
            .HasForeignKey(r => new { r.VersionId, r.DocumentId })
            .HasConstraintName("FK_ARQ_DV_doc")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.SubmittedByUser)
            .WithMany(u => u.SubmittedApprovalRequests)
            .HasForeignKey(r => r.SubmittedBy)
            .HasConstraintName("FK_ARQ_USERS_submitted_by")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.AssignedApproverUser)
            .WithMany(u => u.AssignedApprovalRequests)
            .HasForeignKey(r => r.AssignedApprover)
            .HasConstraintName("FK_ARQ_USERS_assigned_approver")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.DocumentId, r.VersionId, r.SubmissionDate, r.AssignedApprover })
            .IsUnique()
            .HasDatabaseName("UQ_ARQ_doc_ver_sub_approver");

        builder.HasIndex(r => new { r.DocumentId, r.AssignedApprover })
            .IsUnique()
            .HasDatabaseName("UX_ARQ_active_doc_approver")
            .HasFilter("[approval_status] IN (N'Pending', N'Queued')");

        builder.HasIndex(r => new { r.AssignedApprover, r.ApprovalStatus, r.SubmissionDate })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_ARQ_approver_status_date");

        builder.HasIndex(r => new { r.DocumentId, r.VersionId, r.SubmissionDate, r.RequestId })
            .IsDescending(false, false, true, false)
            .HasDatabaseName("IX_ARQ_document_version_sub");

        builder.HasIndex(r => r.SubmittedBy)
            .HasDatabaseName("IX_ARQ_submitted_by");
    }
}
