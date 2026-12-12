using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class ApprovalRoutingRuleConfiguration : IEntityTypeConfiguration<ApprovalRoutingRule>
{
    public void Configure(EntityTypeBuilder<ApprovalRoutingRule> builder)
    {
        builder.ToTable("APPROVAL_ROUTING_RULES", t =>
        {
            t.HasCheckConstraint(
                "CK_ARR_rule_type",
                "[rule_type] IN (N'Primary', N'Backup', N'Sequential', N'ParallelAll', N'ParallelAny')");
        });

        builder.HasKey(r => r.RuleId)
            .HasName("PK_APPROVAL_ROUTING_RULES");

        builder.Property(r => r.RuleId)
            .HasColumnName("rule_id")
            .ValueGeneratedOnAdd();

        builder.Property(r => r.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(r => r.CategoryId)
            .HasColumnName("category_id")
            .IsRequired();

        builder.Property(r => r.ApproverUserId)
            .HasColumnName("approver_user_id")
            .IsRequired();

        builder.Property(r => r.CreatedBy)
            .HasColumnName("created_by")
            .IsRequired();

        builder.Property(r => r.RuleType)
            .HasColumnName("rule_type")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(r => r.IsActive)
            .HasColumnName("is_active")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(r => r.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.HasOne(r => r.Department)
            .WithMany(d => d.ApprovalRoutingRules)
            .HasForeignKey(r => r.DepartmentId)
            .HasConstraintName("FK_ARR_DEPARTMENTS")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Category)
            .WithMany(c => c.ApprovalRoutingRules)
            .HasPrincipalKey(c => new { c.CategoryId, c.DepartmentId })
            .HasForeignKey(r => new { r.CategoryId, r.DepartmentId })
            .HasConstraintName("FK_ARR_CATEGORIES_dept")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.ApproverUser)
            .WithMany(u => u.ApproverRoutingRules)
            .HasForeignKey(r => new { r.ApproverUserId, r.DepartmentId })
            .HasPrincipalKey(u => new { u.UserId, u.ScopeDepartmentKey })
            .HasConstraintName("FK_ARR_USERS_approver_scope")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.CreatedByUser)
            .WithMany(u => u.CreatedRoutingRules)
            .HasForeignKey(r => r.CreatedBy)
            .HasConstraintName("FK_ARR_USERS_created_by")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.DepartmentId, r.CategoryId, r.ApproverUserId, r.RuleType })
            .IsUnique()
            .HasDatabaseName("UX_ARR_active_unique_rule")
            .HasFilter("[is_active] = 1");

        builder.HasIndex(r => new { r.DepartmentId, r.CategoryId, r.IsActive })
            .HasDatabaseName("IX_ARR_dept_cat_active");

        builder.HasIndex(r => new { r.ApproverUserId, r.IsActive })
            .HasDatabaseName("IX_ARR_approver_active");
    }
}
