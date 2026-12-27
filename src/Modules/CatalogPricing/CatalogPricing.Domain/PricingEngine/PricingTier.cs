namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// Which precedence tier a candidate belongs to (Architecture Map §8 precedence order, highest
/// first). <see cref="PriceCalculation.WinningTier"/> only ever reports
/// <see cref="AgreementRate"/>, <see cref="PricingRule"/>, or <see cref="PriceBook"/> — those are
/// the three tiers that can supply a base price. <see cref="DiscountRule"/> is never a base-price
/// source and is never a <c>WinningTier</c> value; it exists purely as the tier tag on
/// <see cref="PricingTraceEntry"/> rows so discount candidates can be grouped/filtered in the
/// trace alongside the three base tiers (see <see cref="PricingEvaluator"/>'s doc comment for the
/// full reasoning behind treating discounts as a reduction applied to whichever base tier
/// resolved below <see cref="AgreementRate"/>, rather than as a fourth base-price source).
///
/// Explicit integer values per architecture rule BE-026 (Architecture Map §15), matching
/// <c>ConflictReasonCode</c>'s own convention.
/// </summary>
public enum PricingTier
{
    /// <summary>Tier 1 (highest): an explicit, active <see cref="CandidateAgreementRate"/> for
    /// this contact and offering. Wins over everything else, including discounts — a negotiated
    /// agreement rate is a final rate, not a base a promotion further reduces.</summary>
    AgreementRate = 0,

    /// <summary>Tier 3: a matched, condition-eligible <see cref="CandidatePricingRule"/> — a
    /// site/resource price book rule. Wins over the plain price-book default entry.</summary>
    PricingRule = 1,

    /// <summary>Tier 4 (lowest priced tier): the offering's plain default entry in a
    /// <see cref="CandidatePriceBook"/>. Used only when no agreement rate and no pricing rule
    /// applies.</summary>
    PriceBook = 2,

    /// <summary>Trace-only tag (Tier 2 in evaluation order, never a <c>WinningTier</c> value):
    /// one or more <see cref="CandidateDiscountRule"/> candidates applied against a
    /// <see cref="PricingRule"/> or <see cref="PriceBook"/> base (never against
    /// <see cref="AgreementRate"/>).</summary>
    DiscountRule = 3,
}
