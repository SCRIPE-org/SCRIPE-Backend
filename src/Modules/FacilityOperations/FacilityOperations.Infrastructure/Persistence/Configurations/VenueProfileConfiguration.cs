using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using FacilityOperations.Domain.Entities;

namespace FacilityOperations.Infrastructure.Persistence.Configurations;

public class VenueProfileConfiguration : IEntityTypeConfiguration<VenueProfile>
{
    public void Configure(EntityTypeBuilder<VenueProfile> builder)
    {
        builder.ToTable("VenueProfiles");
        builder.HasKey(e => e.Id);

        // Tenant-scoped query index — the global tenant filter runs on every read.
        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.SiteId).IsRequired();
        builder.HasIndex(e => e.SiteId);

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(e => new { e.TenantId, e.Code }).IsUnique();

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(1000);
    }
}
