using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CatalogPricing.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration for the entity in the database.
/// </summary>
public class DiscountRuleConfiguration : IEntityTypeConfiguration<DiscountRule>
{
    public void Configure(EntityTypeBuilder<DiscountRule> builder)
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
        builder.HasIndex(e => new
        {
            e.TenantId,
            e.OfferingId,
            e.Priority,
        });

        builder.Property(e => e.StackingPolicy).IsRequired();
        builder.Property(e => e.CalculationType).IsRequired();

        builder.Property(e => e.Value).IsRequired().HasPrecision(18, 4);
        // Nullable: required only for AmountOff (see DiscountCalculationType's doc comment).
        builder.Property(e => e.CurrencyCode).HasMaxLength(3).IsFixedLength();

        // No schema for ConditionJson exists yet — stored unbounded, nullable (a discount rule may
        // have no condition at all, unlike PricingRule.ConditionJson which is required).
        builder.Property(e => e.ConditionJson).IsRequired(false);

        builder.Property(e => e.EffectiveFromUtc).IsRequired();
        builder.Property(e => e.EffectiveToUtc).IsRequired(false);
        builder.HasIndex(e => new { e.EffectiveFromUtc, e.EffectiveToUtc });
    }
}
