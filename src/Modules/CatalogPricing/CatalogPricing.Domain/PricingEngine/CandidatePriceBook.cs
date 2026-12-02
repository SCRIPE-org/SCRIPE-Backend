namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// Tier 4 (lowest priced tier) pricing candidate: the offering's plain default entry in a price
/// book (Architecture Map §8, precedence step 5 — "Default offering price"). Mirrors a resolved
/// <c>PriceBook</c> / <c>PriceBookVersion</c> / <c>PriceEntry</c> triple (Architecture Map §4.3)
/// collapsed into one candidate — the caller has already resolved which book version is
/// effective and which entry matches this offering; this engine still independently re-checks the
/// effective-dating window (defense in depth, never trusting an unverified "this is active" claim
/// from the caller — the same cost/benefit trade <c>ConflictEvaluator</c> makes by re-checking
/// exact interval overlap even though buffers were already baked into
/// <c>ActiveAllocation.Interval</c> upstream).
/// </summary>
public sealed record CandidatePriceBook
{
    public Guid PriceBookId { get; }

    public Guid PriceBookVersionId { get; }

    public Guid OfferingId { get; }

    /// <summary>Breaks ties when more than one price book could apply to the same offering (for
    /// example a tenant-default book and a more specific site-scoped book) — higher wins. The
    /// caller assigns this; this engine does not infer specificity from any other field.</summary>
    public int Priority { get; }

    public decimal UnitPrice { get; }

    public string CurrencyCode { get; }

    public DateTime EffectiveFromUtc { get; }

    public DateTime? EffectiveToUtc { get; }

    public CandidatePriceBook(
        Guid priceBookId,
        Guid priceBookVersionId,
        Guid offeringId,
        int priority,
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

        PriceBookId = priceBookId;
        PriceBookVersionId = priceBookVersionId;
        OfferingId = offeringId;
        Priority = priority;
        UnitPrice = unitPrice;
        CurrencyCode = CurrencyPrecision.ValidateCurrencyCode(currencyCode, nameof(currencyCode));
        EffectiveFromUtc = effectiveFromUtc;
        EffectiveToUtc = effectiveToUtc;
    }
}
