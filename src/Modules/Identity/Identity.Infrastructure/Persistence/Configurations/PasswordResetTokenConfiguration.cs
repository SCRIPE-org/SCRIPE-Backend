using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration defining schema, lengths, defaults, and Oracle-safe indexes for <see cref="PasswordResetToken"/>.
/// </summary>
public class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
        builder.HasKey(t => t.Id);

        builder.Property(t => t.NormalizedEmail).IsRequired().HasMaxLength(256);
        builder.Property(t => t.TokenHash).IsRequired().HasMaxLength(64);
        builder.Property(t => t.Purpose).IsRequired().HasMaxLength(32);
        builder.Property(t => t.AllowedTenantIdsJson).IsRequired().HasMaxLength(4000);
        builder.Property(t => t.FailedAttempts).HasDefaultValue(0);
        builder.Property(t => t.IsConsumed).HasDefaultValue(false);

        builder.HasIndex(t => t.TokenHash).IsUnique().HasDatabaseName("IX_PwdResetTok_Hash");
        builder
            .HasIndex(t => new
            {
                t.NormalizedEmail,
                t.Purpose,
                t.IsConsumed,
                t.ExpiresAt,
            })
            .HasDatabaseName("IX_PwdResetTok_Email_State");
        builder
            .HasIndex(t => new
            {
                t.TargetAdminId,
                t.Purpose,
                t.IsConsumed,
                t.ExpiresAt,
            })
            .HasDatabaseName("IX_PwdResetTok_TargetAdmin");
        builder.HasIndex(t => t.ExpiresAt).HasDatabaseName("IX_PwdResetTok_Expires");
    }
}
