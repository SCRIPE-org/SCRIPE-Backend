namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// Tier 3 pricing candidate: a site/resource price-book rule (Architecture Map §8, precedence
/// step 4 — "Site/resource price book rule", wins over the plain price-book default entry).
/// Mirrors <c>PricingRule</c> (Architecture Map §4.3: <c>Priority</c>, <c>ConditionJson</c>,
/// <c>CalculationType</c>, <c>StackingPolicy</c>) but simplified for this pure engine: whether the
/// rule's <c>ConditionJson</c> matched this request is pre-resolved by the caller into
/// <see cref="ConditionsMatched"/> (arbitrary condition-data evaluation is out of this slice's
/// scope — no schema for <c>ConditionJson</c> exists anywhere in the required reading — exactly as
/// <c>AvailabilityProjection</c> already reflects a caller-side precedence resolution rather than
/// re-deriving it). <see cref="UnitPrice"/> is the rule's own already-calculated resolved price;
/// this engine does not model multiple <c>CalculationType</c> variants for pricing rules (see the
/// work-package report for this scope call).
/// </summary>
public sealed record CandidatePricingRule
{
    public Guid PricingRuleId { get; }

    public Guid OfferingId { get; }

    /// <summary>Evaluation order among applicable rules for the same offering — higher wins.
    /// Ties break deterministically on <see cref="PricingRuleId"/> (see
    /// <see cref="PricingEvaluator"/>), never on input list order.</summary>
    public int Priority { get; }

    /// <summary>Whether this rule's <c>ConditionJson</c> was already evaluated as matching the
    /// request by the caller. A rule with <c>false</c> here is recorded in the trace as rejected
    /// ("conditions not matched") and never wins.</summary>
    public bool ConditionsMatched { get; }

    public decimal UnitPrice { get; }

    public string CurrencyCode { get; }

    public DateTime EffectiveFromUtc { get; }

    public DateTime? EffectiveToUtc { get; }

    public CandidatePricingRule(
        Guid pricingRuleId,
        Guid offeringId,
        int priority,
        bool conditionsMatched,
        decimal unitPrice,
        string currencyCode,
        DateTime effectiveFromUtc,
        DateTime? effectiveToUtc = null
    )
    {
        if (unitPrice < 0)
            throw new ArgumentOutOfRangeException(
                nameof(unitPrice),
                "Unit price must not be negative."
            );
        EffectiveWindow.Validate(effectiveFromUtc, effectiveToUtc);

        PricingRuleId = pricingRuleId;
        OfferingId = offeringId;
        Priority = priority;
        ConditionsMatched = conditionsMatched;
        UnitPrice = unitPrice;
        CurrencyCode = CurrencyPrecision.ValidateCurrencyCode(currencyCode, nameof(currencyCode));
        EffectiveFromUtc = effectiveFromUtc;
        EffectiveToUtc = effectiveToUtc;
    }
}
