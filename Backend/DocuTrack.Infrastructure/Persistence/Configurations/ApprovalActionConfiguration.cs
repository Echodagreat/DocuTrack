using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class ApprovalActionConfiguration : IEntityTypeConfiguration<ApprovalAction>
{
    public void Configure(EntityTypeBuilder<ApprovalAction> builder)
    {
        builder.ToTable("APPROVAL_ACTIONS", t =>
        {
            t.HasCheckConstraint(
                "CK_AA_action_type",
                "[action_type] IN (N'Submitted', N'Approved', N'Rejected', N'Cancelled', N'AutoCancelled')");
        });

        builder.HasKey(a => a.ActionId)
            .HasName("PK_APPROVAL_ACTIONS");

        builder.Property(a => a.ActionId)
            .HasColumnName("action_id")
            .ValueGeneratedOnAdd();

        builder.Property(a => a.RequestId)
            .HasColumnName("request_id")
            .IsRequired();

        builder.Property(a => a.ActedBy)
            .HasColumnName("acted_by")
            .IsRequired(false);

        builder.Property(a => a.ActionType)
            .HasColumnName("action_type")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(a => a.Comments)
            .HasColumnName("comments")
            .HasMaxLength(500)
            .IsRequired(false);

        builder.Property(a => a.ActionDate)
            .HasColumnName("action_date")
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.HasOne(a => a.Request)
            .WithMany(r => r.ApprovalActions)
            .HasForeignKey(a => a.RequestId)
            .HasConstraintName("FK_AA_APPROVAL_REQUESTS")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.ActedByUser)
            .WithMany(u => u.ApprovalActions)
            .HasForeignKey(a => a.ActedBy)
            .HasConstraintName("FK_AA_USERS_acted_by")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => new { a.RequestId, a.ActionDate, a.ActionId })
            .HasDatabaseName("IX_AA_request_date");

        builder.HasIndex(a => a.ActedBy)
            .HasDatabaseName("IX_AA_acted_by");
    }
}
