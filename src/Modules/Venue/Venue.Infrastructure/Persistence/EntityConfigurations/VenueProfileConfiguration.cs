using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Venue.Domain.Entities;

namespace Venue.Infrastructure.Persistence.EntityConfigurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class VenueProfileConfiguration : IEntityTypeConfiguration<VenueProfile>
{
    /// <summary>
    /// Configures the database schema and unique constraints for <see cref="VenueProfile"/>.
    /// </summary>
    /// <param name="builder">Entity type builder for <see cref="VenueProfile"/>.</param>
    public void Configure(EntityTypeBuilder<VenueProfile> builder)
    {
        builder.ToTable("VenueProfiles");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasKey(e => e.Id);

        // Tenant-scoped query index — the global tenant filter runs on every read.
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.SiteId).IsRequired();
        builder.HasIndex(e => e.SiteId);

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(e => new { e.TenantId, e.Code }).IsUnique();

        // Application layer already enforces Name uniqueness per tenant (NameExistsAsync, checked
        // on both Create and Update) — this backs that intent with a real DB constraint so a
        // concurrent-create race can no longer produce two active VenueProfiles with the same
        // Name for the same tenant silently (no error to either caller, nothing to ever catch it
        // after the fact). Scoped the same way as Code's existing unique index.
        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.HasIndex(e => new { e.TenantId, e.Name }).IsUnique();

        builder.Property(e => e.Description).HasMaxLength(1000);

        builder.Property(e => e.RowVersion);
    }
}
