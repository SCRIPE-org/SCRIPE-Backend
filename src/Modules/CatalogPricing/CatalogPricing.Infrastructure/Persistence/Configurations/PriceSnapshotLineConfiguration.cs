using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public sealed class PriceSnapshotLineConfiguration : IEntityTypeConfiguration<PriceSnapshotLine>
{
    public void Configure(EntityTypeBuilder<PriceSnapshotLine> builder)
    {
        builder.HasKey(entity => entity.Id);
        builder.HasIndex(entity => entity.TenantId);
        builder.HasIndex(entity => new { entity.PriceSnapshotId, entity.SortOrder }).IsUnique();
        builder.Property(entity => entity.PriceSnapshotId).IsRequired();
        builder
            .HasOne<PriceSnapshot>()
            .WithMany()
            .HasForeignKey(entity => entity.PriceSnapshotId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Property(entity => entity.Description).IsRequired().HasMaxLength(500);
        builder.Property(entity => entity.LineType).IsRequired();
        builder.Property(entity => entity.Amount).IsRequired().HasPrecision(18, 4);
        builder.Property(entity => entity.SortOrder).IsRequired();
    }
}
