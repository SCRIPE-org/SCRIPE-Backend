using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class PriceSnapshotConfiguration : IEntityTypeConfiguration<PriceSnapshot>
{
    public void Configure(EntityTypeBuilder<PriceSnapshot> builder)
    {
        builder.HasKey(entity => entity.Id);
        builder.HasIndex(entity => entity.TenantId);
        builder
            .HasIndex(entity => new { entity.TenantId, entity.CaptureIdempotencyKey })
            .IsUnique();
        builder.HasIndex(entity => new
        {
            entity.TenantId,
            entity.ReservationId,
            entity.Status,
        });
        builder.HasIndex(entity => new { entity.TenantId, entity.ResourceId });

        builder.Property(entity => entity.PriceQuoteId).IsRequired();
        builder
            .HasOne<PriceQuote>()
            .WithMany()
            .HasForeignKey(entity => entity.PriceQuoteId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(entity => entity.OfferingId).IsRequired();
        builder.Property(entity => entity.ReservationId).IsRequired();
        builder.Property(entity => entity.ResourceId).IsRequired();
        builder.Property(entity => entity.PayerContactId).IsRequired();
        builder.Property(entity => entity.Quantity).IsRequired();
        builder.Property(entity => entity.RequestedStartUtc).IsRequired();
        builder.Property(entity => entity.RequestedEndUtc).IsRequired();
        builder
            .Property(entity => entity.CurrencyCode)
            .IsRequired()
            .HasMaxLength(3)
            .IsFixedLength();
        builder.Property(entity => entity.SubtotalAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(entity => entity.DiscountAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(entity => entity.TaxAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(entity => entity.RoundingAdjustment).IsRequired().HasPrecision(18, 4);
        builder.Property(entity => entity.GrandTotal).IsRequired().HasPrecision(18, 4);
        builder.Property(entity => entity.CaptureIdempotencyKey).IsRequired().HasMaxLength(120);
        builder.Property(entity => entity.Status).IsRequired();
        builder.Property(entity => entity.CapturedAtUtc).IsRequired();

        builder.Property(entity => entity.BranchId).IsRequired(false);
        builder.Property(entity => entity.SiteId).IsRequired(false);
        builder.Property(entity => entity.DepartmentId).IsRequired(false);
        builder.Property(entity => entity.FacilityResourceProfileId).IsRequired(false);
        builder.Property(entity => entity.SourceEntityTypeKey).HasMaxLength(128).IsRequired(false);
        builder.Property(entity => entity.SourceEntityId).IsRequired(false);
        builder.HasIndex(entity => new { entity.TenantId, entity.BranchId });
        builder.HasIndex(entity => new
        {
            entity.TenantId,
            entity.SourceEntityTypeKey,
            entity.SourceEntityId,
        });
    }
}
