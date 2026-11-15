using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class FacilityConfiguration : IEntityTypeConfiguration<Facility>
{
    /// <summary>
    /// Configures the database schema and indexes for <see cref="Facility"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="Facility"/>.</param>
    public void Configure(EntityTypeBuilder<Facility> builder)
    {
        builder.ToTable("Facilities");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        // Code is unique within its owning venue, not tenant-wide — two different venues may
        // both have a "BLD-A".
        builder.HasIndex(e => new { e.VenueProfileId, e.Code }).IsUnique();

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(1000);

        builder
            .HasOne(e => e.VenueProfile)
            .WithMany(v => v.Facilities)
            .HasForeignKey(e => e.VenueProfileId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.RowVersion);
    }
}
