using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for AdminPreference records in the identity schema.
/// </summary>
public class AdminPreferenceConfiguration : IEntityTypeConfiguration<UserPreference>
{
    /// <summary>
    /// Configures the <see cref="AdminPreference"/> entity mapping.
    /// </summary>
    public void Configure(EntityTypeBuilder<UserPreference> builder)
    {
        builder.ToTable("user_preferences");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SchemaVersion).HasDefaultValue(5);
        builder.Property(x => x.ThemeMode).HasMaxLength(32);
        builder.Property(x => x.AccentHue).HasMaxLength(32);
        builder.Property(x => x.InterfaceDensity).HasMaxLength(32);
        builder.Property(x => x.AriaVerbosity).HasMaxLength(32);
        builder.Property(x => x.LanguageCode).HasMaxLength(16);
        builder.Property(x => x.OperatingTimezone).HasMaxLength(64);
        builder.Property(x => x.NumeralSystem).HasMaxLength(32);
        builder.Property(x => x.CalendarSystem).HasMaxLength(32);
        builder.Property(x => x.FirstDayOfWeek).HasMaxLength(16);
        builder.Property(x => x.ToastPosition).HasMaxLength(32).HasDefaultValue("top-right");
        builder.Property(x => x.NotificationMatrixJson).HasMaxLength(4000);
        builder.Property(x => x.LaunchpadHotkeysJson).HasMaxLength(4000);
        builder.Property(x => x.SavedPresetsJson).HasMaxLength(4000);
        builder
            .Property(x => x.StartupPreferencesJson)
            .HasMaxLength(4000)
            .IsUnicode(false)
            .HasDefaultValue("{}");
        builder.Property(x => x.RecordDisplayPreferencesJson).HasMaxLength(4000).IsUnicode(false);
        builder.Property(x => x.HighContrastEnabled).IsRequired().HasDefaultValue(false);
        builder
            .Property(x => x.FontSizeScale)
            .HasMaxLength(16)
            .IsUnicode(false)
            .IsRequired()
            .HasDefaultValue("medium");
        builder.Property(x => x.SidebarCollapsedByDefault).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.RowVersion).HasMaxLength(16).IsConcurrencyToken();

        builder.HasIndex(x => x.UserId).IsUnique();
        builder.HasIndex(x => x.TenantId);

        builder
            .HasOne(x => x.User)
            .WithOne()
            .HasForeignKey<UserPreference>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
