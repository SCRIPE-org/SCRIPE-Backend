namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// Tier 2 pricing candidate: an applicable promotional/discount rule (Architecture Map §8,
/// precedence step 3 — "Applicable promotional/discount rule under permission"). Mirrors
/// <c>DiscountRule</c> (Architecture Map §4.3). "Under permission" is a security concern
/// (<c>catalog-pricing.apply-discount-tax</c>, Architecture Map §10.1) resolved entirely outside
/// this pure Domain-layer engine — the caller must exclude any discount the current actor is not
/// authorized to apply *before* it ever reaches <see cref="PricingEvaluator.Evaluate"/>, the same
/// way <see cref="ConditionsMatched"/> pre-resolves arbitrary <c>ConditionJson</c> matching.
///
/// A discount is always a reduction applied against whichever base tier
/// (<see cref="PricingTier.PricingRule"/> or <see cref="PricingTier.PriceBook"/>) resolved below
/// the agreement-rate tier — never a standalone price. See <see cref="PricingEvaluator"/>'s doc
/// comment for the reasoning: the Architecture Map's additive <c>QuotedAmount</c> formula
/// ("BaseRate ... − Discounts ...") subtracts discounts from a base rather than treating them as
/// an alternate base source.
/// </summary>
public sealed record CandidateDiscountRule
{
    public Guid DiscountRuleId { get; }

    public Guid OfferingId { get; }

    /// <summary>Evaluation order among applicable discounts — higher wins/goes first. Ties break
    /// deterministically on <see cref="DiscountRuleId"/>, never on input list order.</summary>
    public int Priority { get; }

    /// <summary>How this discount combines with other applicable discounts. See
    /// <see cref="PricingEngine.StackingPolicy"/> for the exact combination rule (a work-package
    /// judgment call, disclosed in the work-package report).</summary>
    public StackingPolicy StackingPolicy { get; }

    public DiscountCalculationType CalculationType { get; }

    /// <summary>For <see cref="DiscountCalculationType.PercentageOff"/>: a fraction in [0, 1].
    /// For <see cref="DiscountCalculationType.AmountOff"/>: a non-negative absolute amount in
    /// <see cref="CurrencyCode"/>.</summary>
    public decimal Value { get; }

    /// <summary>Required (and validated) only for <see cref="DiscountCalculationType.AmountOff"/>.
    /// Always <c>null</c> for <see cref="DiscountCalculationType.PercentageOff"/>, which is
    /// currency-agnostic.</summary>
    public string? CurrencyCode { get; }

    /// <summary>Whether this discount's <c>ConditionJson</c> was already evaluated as matching
    /// the request by the caller (see the type doc comment).</summary>
    public bool ConditionsMatched { get; }

    public DateTime EffectiveFromUtc { get; }

    public DateTime? EffectiveToUtc { get; }

    public CandidateDiscountRule(
        Guid discountRuleId,
        Guid offeringId,
        int priority,
        StackingPolicy stackingPolicy,
        DiscountCalculationType calculationType,
        decimal value,
        bool conditionsMatched,
        DateTime effectiveFromUtc,
        DateTime? effectiveToUtc = null,
        string? currencyCode = null
    )
    {
        if (value < 0)
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Discount value must not be negative."
            );

        switch (calculationType)
        {
            case DiscountCalculationType.PercentageOff:
                if (value > 1)
                    throw new ArgumentOutOfRangeException(
                        nameof(value),
                        "A percentage-off discount value must be between 0 and 1."
                    );
                if (currencyCode is not null)
                    throw new ArgumentException(
                        "A percentage-off discount is currency-agnostic and must not carry a currency code.",
                        nameof(currencyCode)
                    );
                break;

            case DiscountCalculationType.AmountOff:
                if (currencyCode is null)
                    throw new ArgumentException(
                        "An amount-off discount must specify the currency its Value is denominated in.",
                        nameof(currencyCode)
                    );
                currencyCode = CurrencyPrecision.ValidateCurrencyCode(
                    currencyCode,
                    nameof(currencyCode)
                );
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(calculationType));
        }

        EffectiveWindow.Validate(effectiveFromUtc, effectiveToUtc);

        DiscountRuleId = discountRuleId;
        OfferingId = offeringId;
        Priority = priority;
        StackingPolicy = stackingPolicy;
        CalculationType = calculationType;
        Value = value;
        CurrencyCode = currencyCode;
        ConditionsMatched = conditionsMatched;
        EffectiveFromUtc = effectiveFromUtc;
        EffectiveToUtc = effectiveToUtc;
    }
}
