using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.Configurations;

public class FacilityConfiguration : IEntityTypeConfiguration<Facility>
{
    public void Configure(EntityTypeBuilder<Facility> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        // Code is unique within its owning venue, not tenant-wide — two different venues may
        // both have a "BLD-A".
        builder.HasIndex(e => new { e.VenueProfileId, e.Code }).IsUnique();

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(1000);

        builder.HasOne(e => e.VenueProfileNavigation)
            .WithMany(v => v.Facilities)
            .HasForeignKey(e => e.VenueProfileId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.RowVersion)
            .IsRowVersion();
    }
}
