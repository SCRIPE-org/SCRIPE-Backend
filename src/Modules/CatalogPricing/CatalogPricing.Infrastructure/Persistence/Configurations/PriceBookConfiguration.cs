using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PriceBookConfiguration : IEntityTypeConfiguration<PriceBook>
{
    public void Configure(EntityTypeBuilder<PriceBook> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);

        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(e => new { e.TenantId, e.Code }).IsUnique();

        builder.Property(e => e.Description).HasMaxLength(2000);
        builder.Property(e => e.DefaultCurrencyCode).IsRequired().HasMaxLength(3).IsFixedLength();

        builder.Property(e => e.Status).IsRequired();
        builder.HasIndex(e => new { e.TenantId, e.Status });
    }
}
