using DocuTrack.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocuTrack.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("USERS", t =>
        {
            t.HasCheckConstraint(
                "CK_USERS_account_status",
                "[account_status] IN (N'Active', N'Inactive', N'Locked')");
        });

        builder.HasKey(u => u.UserId)
            .HasName("PK_USERS");

        builder.Property(u => u.UserId)
            .HasColumnName("user_id")
            .ValueGeneratedOnAdd();

        builder.Property(u => u.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired(false);

        builder.Property(u => u.FullName)
            .HasColumnName("full_name")
            .HasMaxLength(70)
            .IsRequired();

        builder.Property(u => u.Email)
            .HasColumnName("email")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(u => u.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(u => u.AccountStatus)
            .HasColumnName("account_status")
            .HasMaxLength(20)
            .IsRequired();

        builder.HasOne(u => u.Department)
            .WithMany(d => d.Users)
            .HasForeignKey(u => u.DepartmentId)
            .HasConstraintName("FK_USERS_DEPARTMENTS")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(u => u.Email)
            .IsUnique()
            .HasDatabaseName("UQ_USERS_email");

        builder.HasIndex(u => new { u.DepartmentId, u.AccountStatus })
            .HasDatabaseName("IX_USERS_department_status");
    }
}
