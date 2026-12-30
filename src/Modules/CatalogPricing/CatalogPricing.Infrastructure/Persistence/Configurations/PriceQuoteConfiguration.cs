using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PriceQuoteConfiguration : IEntityTypeConfiguration<PriceQuote>
{
    public void Configure(EntityTypeBuilder<PriceQuote> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.QuoteNumber).IsRequired().HasMaxLength(50);
        // Architecture Map Â§13.1 / Test-Security-Migration Matrix Â§5.4: PriceQuote unique
        // (TenantId, QuoteNumber).
        builder.HasIndex(e => new { e.TenantId, e.QuoteNumber }).IsUnique();
        builder.Property(e => e.CalculationIdempotencyKey).HasMaxLength(120);
        builder.HasIndex(e => new { e.TenantId, e.CalculationIdempotencyKey }).IsUnique();

        builder.Property(e => e.OfferingId).IsRequired();
        builder
            .HasOne<Offering>()
            .WithMany()
            .HasForeignKey(e => e.OfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        // Cross-module RSB id — indexed, never FK'd.
        builder.Property(e => e.SchedulableResourceId);
        builder.HasIndex(e => new { e.TenantId, e.SchedulableResourceId });

        // Cross-module id (Contacts ContactId) — indexed, never FK'd (AGENTS.md Â§6.1).
        builder.Property(e => e.ContactId).IsRequired();
        builder.HasIndex(e => new { e.TenantId, e.ContactId });

        builder.Property(e => e.Quantity).IsRequired();

        builder.Property(e => e.RequestedStartUtc).IsRequired();
        builder.Property(e => e.RequestedEndUtc).IsRequired();

        builder.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(3).IsFixedLength();

        builder.Property(e => e.SubtotalAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.DiscountAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.TaxAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.RoundingAdjustment).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.GrandTotal).IsRequired().HasPrecision(18, 4);

        builder.Property(e => e.Status).IsRequired();

        builder.Property(e => e.ExpiresAtUtc).IsRequired();
        // Architecture Map Â§13.1: PriceQuote index (ExpiresAtUtc, Status) — the quote-expiry sweep.
        builder.HasIndex(e => new { e.ExpiresAtUtc, e.Status });

        builder.Property(e => e.BranchId).IsRequired(false);
        builder.Property(e => e.SiteId).IsRequired(false);
        builder.Property(e => e.DepartmentId).IsRequired(false);
        builder.Property(e => e.FacilityResourceProfileId).IsRequired(false);
        builder.Property(e => e.SourceEntityTypeKey).HasMaxLength(128).IsRequired(false);
        builder.Property(e => e.SourceEntityId).IsRequired(false);
        builder.HasIndex(e => new { e.TenantId, e.BranchId });
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.SourceEntityTypeKey,
            e.SourceEntityId,
        });
    }
}
