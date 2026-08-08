namespace CatalogPricing.Domain.Entities;

/// <summary>
/// How a <see cref="DiscountRule"/>'s <see cref="DiscountRule.Value"/> reduces a base amount.
/// Deliberately the same member names and values as
/// <c>CatalogPricing.Domain.PricingEngine.DiscountCalculationType</c> (the sibling pure-engine
/// work package's decoupled candidate type) so a future mapper's translation is a trivial 1:1
/// assignment. Explicit integer values per architecture rule BE-026.
/// </summary>
public enum DiscountCalculationType
{
    /// <summary><see cref="DiscountRule.Value"/> is a fraction in [0, 1] (e.g. 0.10 = 10% off).
    /// Currency-agnostic — <see cref="DiscountRule.CurrencyCode"/> is unused for this type.</summary>
    PercentageOff = 0,

    /// <summary><see cref="DiscountRule.Value"/> is an absolute amount in
    /// <see cref="DiscountRule.CurrencyCode"/>. Requires <see cref="DiscountRule.CurrencyCode"/> to
    /// match the request's currency to be eligible — never implicitly converted.</summary>
    AmountOff = 1,
}
