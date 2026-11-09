using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// An applicable promotional/discount rule (Architecture Map §4.3). Mirrors
/// <c>CandidateDiscountRule</c> in <c>CatalogPricing.Domain.PricingEngine</c> — a reduction applied
/// against whichever base tier (<see cref="PricingRule"/> or <see cref="PriceEntry"/>) resolved
/// below the agreement-rate tier (Architecture Map §8: "QuotedAmount = BaseRate ... − Discounts
/// ..."), never a standalone price and never layered on top of an active
/// <see cref="CustomerAgreementRate"/>. "Under permission" (Architecture Map §8 precedence step 3)
/// is enforced by the <c>catalog-pricing.apply-discount-tax</c> capability at the future
/// Application-layer boundary, not by this entity.
/// </summary>
public class DiscountRule : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the offering this discount can apply to.</summary>
    public Guid OfferingId { get; set; }

    /// <summary>Evaluation order among applicable discounts — higher wins/goes first. Matches
    /// <c>CandidateDiscountRule.Priority</c>'s exact semantics.</summary>
    public int Priority { get; set; }

    public StackingPolicy StackingPolicy { get; set; } = StackingPolicy.Exclusive;

    public DiscountCalculationType CalculationType { get; set; } =
        DiscountCalculationType.PercentageOff;

    /// <summary>For <see cref="DiscountCalculationType.PercentageOff"/>: a fraction in [0, 1]. For
    /// <see cref="DiscountCalculationType.AmountOff"/>: a non-negative absolute amount in
    /// <see cref="CurrencyCode"/>.</summary>
    public decimal Value { get; set; }

    /// <summary>Required only for <see cref="DiscountCalculationType.AmountOff"/>. Null for
    /// <see cref="DiscountCalculationType.PercentageOff"/>, which is currency-agnostic.</summary>
    public string? CurrencyCode { get; set; }

    /// <summary>Arbitrary condition data this discount requires to match (e.g. promo code, booking
    /// window). No schema exists yet — evaluating this JSON against a request is future
    /// Application-layer work, matching <see cref="PricingRule.ConditionJson"/>'s own scope note.</summary>
    public string? ConditionJson { get; set; }

    public DateTime EffectiveFromUtc { get; set; }

    /// <summary>Null means open-ended (still effective).</summary>
    public DateTime? EffectiveToUtc { get; set; }
}
