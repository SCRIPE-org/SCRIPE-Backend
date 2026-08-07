using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Infrastructure.Persistence.Configurations;

public class AvailabilityWindowConfiguration : IEntityTypeConfiguration<AvailabilityWindow>
{
    public void Configure(EntityTypeBuilder<AvailabilityWindow> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.ResourceId).IsRequired();
        builder.HasOne<SchedulableResource>()
            .WithMany()
            .HasForeignKey(e => e.ResourceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.AvailabilityCalendarId).IsRequired();
        builder.HasIndex(e => e.AvailabilityCalendarId);

        builder.Property(e => e.DayOfWeek).IsRequired();
        builder.Property(e => e.StartLocal).IsRequired();
        builder.Property(e => e.EndLocal).IsRequired();
    }
}
