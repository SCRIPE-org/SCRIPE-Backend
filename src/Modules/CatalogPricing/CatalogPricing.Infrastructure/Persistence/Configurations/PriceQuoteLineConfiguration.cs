using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PriceQuoteLineConfiguration : IEntityTypeConfiguration<PriceQuoteLine>
{
    public void Configure(EntityTypeBuilder<PriceQuoteLine> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.PriceQuoteId).IsRequired();
        builder
            .HasOne<PriceQuote>()
            .WithMany()
            .HasForeignKey(e => e.PriceQuoteId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.PriceQuoteId, e.SortOrder });

        builder.Property(e => e.Description).IsRequired().HasMaxLength(500);
        builder.Property(e => e.LineType).IsRequired();
        builder.Property(e => e.Amount).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.SortOrder).IsRequired();
    }
}
