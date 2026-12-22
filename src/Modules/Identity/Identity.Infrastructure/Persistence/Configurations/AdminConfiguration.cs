using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining tables, database indexes, maximum string lengths, decimal precisions, and foreign key relations for Admin records.
/// </summary>
public class AdminConfiguration : IEntityTypeConfiguration<global::Identity.Domain.Entities.User>
{
    /// <summary>
    /// Configures the <see cref="Admin"/> entity mapping.
    /// </summary>
    public void Configure(EntityTypeBuilder<global::Identity.Domain.Entities.User> builder)
    {
        builder.ToTable("Admins");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Username).IsRequired().HasMaxLength(100);
        builder.Property(a => a.PasswordHash).IsRequired().HasMaxLength(200);
        builder.Property(a => a.FirstName).HasMaxLength(100);
        builder.Property(a => a.LastName).HasMaxLength(100);
        builder.Property(a => a.PhoneNumber).HasMaxLength(20);
        builder.Property(a => a.Email).IsRequired().HasMaxLength(200);

        // Account setup token fields
        builder.Property(a => a.AccountSetupTokenHash).HasMaxLength(200);
        builder.Property(a => a.IsAccountActivated).HasDefaultValue(false);

        // Magic-link login token fields (passwordless, 10-min TTL, single-use)
        builder.Property(a => a.MagicLinkTokenHash).HasMaxLength(64);
        builder.Property(a => a.MagicLinkTokenExpiry).IsRequired(false);

        // Magic-link password-reset token fields (same shape/lifetime as the login pair above,
        // kept separate since they protect different operations)
        builder.Property(a => a.PasswordResetTokenHash).HasMaxLength(64);
        builder.Property(a => a.PasswordResetTokenExpiry).IsRequired(false);

        // 2FA Fields
        builder.Property(a => a.TwoFactorSecret).HasMaxLength(512);
        builder.Property(a => a.IsTwoFactorEnabled).HasDefaultValue(false);
        builder.Property(a => a.BackupCodesJson).HasMaxLength(2000);
        builder.Property(a => a.LastTwoFactorCodeUsed).HasMaxLength(100);

        // Enterprise B2B Dossier Fields
        builder.Property(a => a.StaffCode).HasMaxLength(50);
        builder.Property(a => a.Bio).HasMaxLength(1000);
        builder.Property(a => a.ClubAffiliation).HasMaxLength(150);
        builder.Property(a => a.ActiveBranchName).HasMaxLength(150);
        builder.Property(a => a.IsAvailableForOperations).HasDefaultValue(true);

        builder.HasIndex(a => a.Username).IsUnique();
        // Email unique per tenant (composite index) — allows same email across tenants
        builder.HasIndex(a => new { a.TenantId, a.Email }).IsUnique();
        // Standalone email index for login-by-email lookups (composite {TenantId,Email}
        // can't be used when TenantId is not in the WHERE clause)
        builder.HasIndex(a => a.Email);
        builder.HasIndex(a => a.IsDeleted);
        builder.HasIndex(a => a.TenantId);
        builder.HasIndex(a => a.IsActive);
        builder.HasIndex(a => new
        {
            a.TenantId,
            a.IsActive,
            a.IsDeleted,
        });
        // Index for token lookup during account activation
        builder.HasIndex(a => a.AccountSetupTokenHash);
        builder.Property(a => a.AccountSetupTokenFailedAttempts).HasDefaultValue(0);
        // Index for magic-link token lookup
        builder.HasIndex(a => a.MagicLinkTokenHash);
        // Index for magic-link password-reset token lookup
        builder.HasIndex(a => a.PasswordResetTokenHash);

        builder.Ignore(a => a.DomainEvents);
        builder.Property(a => a.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder
            .HasMany(a => a.AdminRoles)
            .WithOne(ar => ar.Admin)
            .HasForeignKey(ar => ar.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
