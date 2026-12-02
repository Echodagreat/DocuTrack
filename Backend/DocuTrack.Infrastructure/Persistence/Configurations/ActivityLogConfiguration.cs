using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class ActivityLogConfiguration : IEntityTypeConfiguration<ActivityLog>
{
    public void Configure(EntityTypeBuilder<ActivityLog> builder)
    {
        builder.ToTable("ACTIVITY_LOGS");

        builder.HasKey(l => l.LogId)
            .HasName("PK_ACTIVITY_LOGS");

        builder.Property(l => l.LogId)
            .HasColumnName("log_id")
            .ValueGeneratedOnAdd();

        builder.Property(l => l.UserId)
            .HasColumnName("user_id")
            .IsRequired(false);

        builder.Property(l => l.ActivityType)
            .HasColumnName("activity_type")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(l => l.ActivityDetails)
            .HasColumnName("activity_details")
            .HasMaxLength(500)
            .IsRequired(false);

        builder.Property(l => l.ActivityDate)
            .HasColumnName("activity_date")
            .HasColumnType("datetime2(7)")
            .HasDefaultValueSql("SYSUTCDATETIME()")
            .IsRequired();

        builder.HasOne(l => l.User)
            .WithMany(u => u.ActivityLogs)
            .HasForeignKey(l => l.UserId)
            .HasConstraintName("FK_AL_USERS")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => new { l.ActivityDate, l.ActivityType })
            .IsDescending(true, false)
            .HasDatabaseName("IX_AL_date_type");

        builder.HasIndex(l => new { l.UserId, l.ActivityDate })
            .IsDescending(false, true)
            .HasDatabaseName("IX_AL_user_date");
    }
}
