using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class OfferingConfiguration : IEntityTypeConfiguration<Offering>
{
    public void Configure(EntityTypeBuilder<Offering> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.CatalogItemId).IsRequired();
        // Same-module reference, no navigation back (matches Reservation.ResourceId's own
        // same-module-reference precedent).
        builder
            .HasOne<CatalogItem>()
            .WithMany()
            .HasForeignKey(e => e.CatalogItemId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TenantId, e.CatalogItemId });

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(2000);

        builder.Property(e => e.Status).IsRequired();
        builder.HasIndex(e => new { e.TenantId, e.Status });

        builder.Property(e => e.DefaultCurrencyCode).IsRequired().HasMaxLength(3).IsFixedLength();

        builder.Property(e => e.TaxCategoryId).IsRequired(false);
        builder
            .HasOne<TaxCategory>()
            .WithMany()
            .HasForeignKey(e => e.TaxCategoryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TenantId, e.TaxCategoryId });

        builder.Property(e => e.PricingUnit).IsRequired();

        builder.Property(e => e.BranchId).IsRequired(false);
        builder.Property(e => e.SiteId).IsRequired(false);
        builder.Property(e => e.DepartmentId).IsRequired(false);
        builder.HasIndex(e => new { e.TenantId, e.BranchId });
    }
}
