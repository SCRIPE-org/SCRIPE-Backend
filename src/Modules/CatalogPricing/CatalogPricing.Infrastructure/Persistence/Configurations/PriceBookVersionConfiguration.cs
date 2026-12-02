using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PriceBookVersionConfiguration : IEntityTypeConfiguration<PriceBookVersion>
{
    public void Configure(EntityTypeBuilder<PriceBookVersion> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.PriceBookId).IsRequired();
        builder
            .HasOne<PriceBook>()
            .WithMany()
            .HasForeignKey(e => e.PriceBookId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.VersionNumber).IsRequired();
        builder
            .HasIndex(e => new
            {
                e.TenantId,
                e.PriceBookId,
                e.VersionNumber,
            })
            .IsUnique();

        builder.Property(e => e.Status).IsRequired();

        builder.Property(e => e.EffectiveFromUtc).IsRequired();
        builder.Property(e => e.EffectiveToUtc).IsRequired(false);
        // Effective-version lookup: GetEffectiveVersionAsync filters PriceBookId + Status +
        // EffectiveFromUtc/EffectiveToUtc together.
        builder.HasIndex(e => new
        {
            e.PriceBookId,
            e.Status,
            e.EffectiveFromUtc,
            e.EffectiveToUtc,
        });

        builder.Property(e => e.PublishedAtUtc).IsRequired(false);
        builder.Property(e => e.ConfigurationIdempotencyKey).HasMaxLength(120);
        builder.HasIndex(e => new { e.TenantId, e.ConfigurationIdempotencyKey }).IsUnique();
    }
}
