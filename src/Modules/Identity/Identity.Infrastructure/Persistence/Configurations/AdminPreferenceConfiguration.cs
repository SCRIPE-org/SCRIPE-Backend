using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Identity.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework configuration for AdminPreference records in the identity schema.
/// </summary>
public class AdminPreferenceConfiguration : IEntityTypeConfiguration<AdminPreference>
{
    public void Configure(EntityTypeBuilder<AdminPreference> builder)
    {
        builder.ToTable("admin_preferences", "identity");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ThemeMode).HasMaxLength(32);
        builder.Property(x => x.AccentHue).HasMaxLength(32);
        builder.Property(x => x.InterfaceDensity).HasMaxLength(32);
        builder.Property(x => x.ColorBlindMode).HasMaxLength(32);
        builder.Property(x => x.AriaVerbosity).HasMaxLength(32);
        builder.Property(x => x.LanguageCode).HasMaxLength(16);
        builder.Property(x => x.OperatingTimezone).HasMaxLength(64);
        builder.Property(x => x.NumeralSystem).HasMaxLength(32);
        builder.Property(x => x.CalendarSystem).HasMaxLength(32);
        builder.Property(x => x.FirstDayOfWeek).HasMaxLength(16);
        builder.Property(x => x.TelemetryUnitSystem).HasMaxLength(32);
        builder.Property(x => x.TacticalIdentityJson).HasMaxLength(4000);
        builder.Property(x => x.AiCopilotPersonaJson).HasMaxLength(4000);
        builder.Property(x => x.NotificationMatrixJson).HasMaxLength(4000);
        builder.Property(x => x.LaunchpadHotkeysJson).HasMaxLength(4000);
        builder.Property(x => x.SavedPresetsJson).HasMaxLength(4000);
        builder.Property(x => x.ExpenseLedgerJson).HasMaxLength(4000);

        builder.HasIndex(x => x.AdminId).IsUnique();
        builder.HasIndex(x => x.TenantId);

        builder
            .HasOne(x => x.Admin)
            .WithOne()
            .HasForeignKey<AdminPreference>(x => x.AdminId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
