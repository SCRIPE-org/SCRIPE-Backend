using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class PriceQuoteOverrideConfiguration : IEntityTypeConfiguration<PriceQuoteOverride>
{
    public void Configure(EntityTypeBuilder<PriceQuoteOverride> builder)
    {
        builder.HasKey(e => e.Id);
        builder.HasIndex(e => e.TenantId);
        builder.Property(e => e.PriceQuoteId).IsRequired();
        builder
            .HasOne<PriceQuote>()
            .WithMany()
            .HasForeignKey(e => e.PriceQuoteId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TenantId, e.PriceQuoteId }).IsUnique();
        builder.Property(e => e.OriginalGrandTotal).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.AdjustmentAmount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.OverriddenGrandTotal).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.Reason).IsRequired().HasMaxLength(500);
        builder.Property(e => e.ActorId).IsRequired();
        builder.Property(e => e.AppliedAtUtc).IsRequired();
        builder.Property(e => e.IdempotencyKey).IsRequired().HasMaxLength(120);
        builder.HasIndex(e => new { e.TenantId, e.IdempotencyKey }).IsUnique();
    }
}
