namespace CatalogPricing.Domain.PricingEngine;

/// <summary>How a <see cref="CandidateDiscountRule"/>'s <c>Value</c> reduces the running amount.
/// Explicit integer values per architecture rule BE-026.</summary>
/// <summary>
/// Represents the DiscountCalculationType type.
/// </summary>
public enum DiscountCalculationType
{
    /// <summary>Value is a fraction in [0, 1] (e.g. 0.10 = 10% off). Reduces the running amount
    /// by <c>runningAmount * Value</c>. Currency-agnostic â€” applies regardless of
    /// <see cref="CandidateDiscountRule.CurrencyCode"/>, which is unused for this type.</summary>
    PercentageOff = 0,

    /// <summary>Value is an absolute amount in <see cref="CandidateDiscountRule.CurrencyCode"/>.
    /// Reduces the running amount by exactly <c>Value</c> (never below zero). Requires
    /// <see cref="CandidateDiscountRule.CurrencyCode"/> to match the request's currency to be
    /// eligible â€” an amount-off discount denominated in a different currency is not implicitly
    /// converted; it is simply not applied.</summary>
    AmountOff = 1,
}
