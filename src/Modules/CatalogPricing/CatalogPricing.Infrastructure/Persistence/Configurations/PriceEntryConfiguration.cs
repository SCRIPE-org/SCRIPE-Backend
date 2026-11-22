using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PriceEntryConfiguration : IEntityTypeConfiguration<PriceEntry>
{
    public void Configure(EntityTypeBuilder<PriceEntry> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.PriceBookVersionId).IsRequired();
        builder
            .HasOne<PriceBookVersion>()
            .WithMany()
            .HasForeignKey(e => e.PriceBookVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.OfferingId).IsRequired();
        builder
            .HasOne<Offering>()
            .WithMany()
            .HasForeignKey(e => e.OfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        // At most one entry per offering within a given price book version.
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.PriceBookVersionId,
                e.OfferingId,
            })
            .IsUnique();

        builder.Property(e => e.Priority).IsRequired();

        builder.Property(e => e.UnitPrice).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(3).IsFixedLength();
    }
}
