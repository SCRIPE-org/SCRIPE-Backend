using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class ResourceRentalOfferingConfiguration : IEntityTypeConfiguration<ResourceRentalOffering>
{
    public void Configure(EntityTypeBuilder<ResourceRentalOffering> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.OfferingId).IsRequired();
        builder
            .HasOne<Offering>()
            .WithMany()
            .HasForeignKey(e => e.OfferingId)
            .OnDelete(DeleteBehavior.Restrict);
        // 1:1 specialization of Offering.
        builder.HasIndex(e => new { e.TenantId, e.OfferingId }).IsUnique();

        builder.Property(e => e.PriceBookId).IsRequired(false);
        builder
            .HasOne<PriceBook>()
            .WithMany()
            .HasForeignKey(e => e.PriceBookId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TenantId, e.PriceBookId });
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(1L);

        // Cross-module id (ResourceSchedulingBooking.SchedulableResource) — indexed, never FK'd
        // (AGENTS.md Â§6.1: no cross-module EF navigation/FK).
        builder.Property(e => e.ResourceId).IsRequired();
        builder.HasIndex(e => e.ResourceId);

        builder.Property(e => e.MinDurationMinutes).IsRequired(false);
        builder.Property(e => e.MaxDurationMinutes).IsRequired(false);
        builder.Property(e => e.IncrementMinutes).IsRequired(false);
    }
}
