using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for customer account records.
/// </summary>
public class CustomerAccountConfiguration : IEntityTypeConfiguration<CustomerAccount>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<CustomerAccount> builder)
    {
        builder.HasKey(u => u.Id);

        builder.Property(u => u.Username).IsRequired().HasMaxLength(100);
        builder.Property(u => u.PasswordHash).IsRequired().HasMaxLength(200);

        builder
            .HasOne(u => u.Tenant)
            .WithMany()
            .HasForeignKey(u => u.TenantId)
            .IsRequired(true)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(u => u.Email).HasMaxLength(100);
        builder.Property(u => u.PhoneNumber).HasMaxLength(20);
        builder.Property(u => u.FirstName).HasMaxLength(100);
        builder.Property(u => u.LastName).HasMaxLength(100);
        builder.Property(u => u.NationalId).HasMaxLength(50);
        builder.Property(u => u.ImagePath).HasMaxLength(500);

        // 2FA Fields
        builder.Property(u => u.TwoFactorSecret).HasMaxLength(512);
        builder.Property(u => u.IsTwoFactorEnabled).HasDefaultValue(false);
        builder.Property(u => u.BackupCodesJson).HasMaxLength(2000);
        builder.Property(u => u.LastTwoFactorCodeUsed).HasMaxLength(100);

        // Bulk Onboarding Parity Fields
        builder.Property(u => u.IsAccountActivated).HasDefaultValue(true);
        builder.Property(u => u.MustChangePassword).HasDefaultValue(false);
        builder.Property(u => u.AccountSetupTokenHash).HasMaxLength(200);
        builder.Property(u => u.AccountSetupTokenFailedAttempts).HasDefaultValue(0);

        builder.HasIndex(u => u.Username).IsUnique();
        builder.HasIndex(u => u.Email).IsUnique();
        builder.HasIndex(u => u.PhoneNumber);
        builder.HasIndex(u => u.IsDeleted);
        builder.HasIndex(u => u.TenantId);
        builder.HasIndex(u => new
        {
            u.TenantId,
            u.IsActive,
            u.IsDeleted,
        });

        builder.Ignore(u => u.DomainEvents);
    }
}
