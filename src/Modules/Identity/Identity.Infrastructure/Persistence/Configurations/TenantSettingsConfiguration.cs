using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for <see cref="TenantSettings"/> security policy defaults.
/// </summary>
public class TenantSettingsConfiguration : IEntityTypeConfiguration<TenantSettings>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<TenantSettings> builder)
    {
        builder.Property(s => s.PasswordRequireLowercase).IsRequired().HasDefaultValue(false);
        builder
            .Property(s => s.PasswordHistoryCount)
            .IsRequired()
            .HasDefaultValue(5)
            .HasSentinel(-1);
        builder.Property(s => s.CheckBreachedPasswords).IsRequired();
        builder
            .Property(s => s.AuthenticationMode)
            .IsRequired()
            .HasDefaultValue(Identity.Domain.Enums.TenantAuthenticationMode.Hybrid);
        builder
            .Property(s => s.AllowOwnerBreakGlassLocalLogin)
            .IsRequired()
            .HasDefaultValue(true)
            .HasSentinel(false);
        builder.Property(s => s.OverviewLayoutJson).HasMaxLength(10000);
        builder.Property(s => s.DefaultThemeMode).HasMaxLength(16).IsUnicode(false);
        builder.Property(s => s.DefaultLanguage).HasMaxLength(16).IsUnicode(false);
        builder.Property(s => s.AllowedUserPreferencePathsJson).HasMaxLength(5000);
    }
}
