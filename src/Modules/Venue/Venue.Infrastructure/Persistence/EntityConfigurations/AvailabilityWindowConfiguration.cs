using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class AvailabilityWindowConfiguration : IEntityTypeConfiguration<AvailabilityWindow>
{
    /// <summary>
    /// Configures the database schema and indexes for <see cref="AvailabilityWindow"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="AvailabilityWindow"/>.</param>
    public void Configure(EntityTypeBuilder<AvailabilityWindow> builder)
    {
        builder.ToTable("AvailabilityWindows");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.ResourceId).IsRequired();
        builder
            .HasOne<SchedulableResource>()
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
