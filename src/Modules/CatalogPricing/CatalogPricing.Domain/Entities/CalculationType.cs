namespace CatalogPricing.Domain.Entities;

/// <summary>
/// How a <see cref="PricingRule"/> resolves its own <see cref="PricingRule.UnitPrice"/>. No schema
/// for this exists anywhere in the required reading (Architecture Map §4.3 names the
/// <c>CalculationType</c> field but not its members) — this is a work-package judgment call,
/// disclosed here the same way the sibling pricing-engine work package discloses its own
/// <c>StackingPolicy</c>/rounding-mode calls. The pure engine's <c>CandidatePricingRule</c>
/// deliberately does not branch on this (it takes the rule's already-resolved
/// <see cref="PricingRule.UnitPrice"/> as-is); interpreting <see cref="PercentageAdjustment"/>
/// against a base rate is future Application-layer work, out of this work package's scope.
/// Explicit integer values per architecture rule BE-026.
/// </summary>
public enum CalculationType
{
    /// <summary><see cref="PricingRule.UnitPrice"/> is used as an absolute price, as-is.</summary>
    FixedPrice = 0,

    /// <summary><see cref="PricingRule.UnitPrice"/> is interpreted as a fractional adjustment
    /// against the offering's own default price (future work: the calculation logic that reads
    /// this value is not built in this work package).</summary>
    PercentageAdjustment = 1,
}
