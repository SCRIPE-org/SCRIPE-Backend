namespace CatalogPricing.Domain.Entities;

/// <summary>
/// How a <see cref="PricingRule"/> or <see cref="DiscountRule"/> combines with other applicable
/// rules/discounts on the same request. Deliberately the same two-value shape and member names as
/// <c>CatalogPricing.Domain.PricingEngine.StackingPolicy</c> (a different, decoupled type owned by
/// the sibling work package building the pure pricing-precedence engine in that folder — see its
/// own doc comment, which discloses this as a work-package judgment call: neither the Architecture
/// Map §8 nor the Decision Register enumerates <c>StackingPolicy</c>'s values). Kept identical here
/// so a future Application-layer mapper's translation between this persisted entity field and the
/// engine's candidate value type is a trivial 1:1 assignment, not a lossy re-interpretation.
/// Explicit integer values per architecture rule BE-026.
/// </summary>
public enum StackingPolicy
{
    /// <summary>Does not combine with any other rule/discount at the same offering.</summary>
    Exclusive = 0,

    /// <summary>Combines with other <see cref="Cumulative"/> rules/discounts, applied in
    /// descending-priority order.</summary>
    Cumulative = 1,
}
