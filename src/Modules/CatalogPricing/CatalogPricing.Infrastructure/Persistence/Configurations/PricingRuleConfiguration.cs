using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class PricingRuleConfiguration : IEntityTypeConfiguration<PricingRule>
{
    public void Configure(EntityTypeBuilder<PricingRule> builder)
    {
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => e.TenantId);

        builder.Property(e => e.OfferingId).IsRequired();
        builder
            .HasOne<Offering>()
            .WithMany()
            .HasForeignKey(e => e.OfferingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.Priority).IsRequired();
        // A future Application handler evaluates candidates for an offering ordered by priority.
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.OfferingId,
            e.Priority,
        });

        // No schema for ConditionJson exists yet — stored unbounded (matches DiscountRule.ConditionJson).
        builder.Property(e => e.ConditionJson).IsRequired();

        builder.Property(e => e.CalculationType).IsRequired();
        builder.Property(e => e.StackingPolicy).IsRequired();

        builder.Property(e => e.UnitPrice).IsRequired().HasPrecision(18, 4);
        builder.Property(e => e.CurrencyCode).IsRequired().HasMaxLength(3).IsFixedLength();

        builder.Property(e => e.EffectiveFromUtc).IsRequired();
        builder.Property(e => e.EffectiveToUtc).IsRequired(false);
        builder.HasIndex(e => new { e.EffectiveFromUtc, e.EffectiveToUtc });
    }
}
