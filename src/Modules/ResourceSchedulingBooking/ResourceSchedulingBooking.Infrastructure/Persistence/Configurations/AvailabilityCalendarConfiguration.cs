using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Configurations;

public class AvailabilityCalendarConfiguration : IEntityTypeConfiguration<AvailabilityCalendar>
{
    public void Configure(EntityTypeBuilder<AvailabilityCalendar> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.ResourceId).IsRequired();
        // Same-module FK to SchedulableResource with no navigation property in either direction
        // (SchedulableResource.cs is Slice A's shipped file and is out of this slice's scope).
        builder.HasOne<SchedulableResource>()
            .WithMany()
            .HasForeignKey(e => e.ResourceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.TimeZoneId).IsRequired().HasMaxLength(100);
        builder.Property(e => e.EffectiveFrom).IsRequired();
        builder.Property(e => e.Version)
            .IsRequired()
            .HasDefaultValue(1L)
            .IsConcurrencyToken();

        // Test/Security/Migration Matrix §5.4: Index ResourceId+EffectiveFrom+EffectiveTo+Status.
        builder.HasIndex(e => new { e.ResourceId, e.EffectiveFrom, e.EffectiveTo, e.Status });

        builder.HasMany(e => e.Windows)
            .WithOne(w => w.AvailabilityCalendarNavigation)
            .HasForeignKey(w => w.AvailabilityCalendarId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
