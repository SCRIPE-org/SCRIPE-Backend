namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// Tier 1 (highest precedence) pricing candidate: an explicit, customer-specific negotiated rate
/// (Architecture Map §8, precedence steps 1-2 — collapsed to a single tier here; see
/// <see cref="PricingEvaluator"/>'s doc comment for why). Mirrors
/// <c>CustomerAgreementRate</c> (Architecture Map §4.3) but is its own fresh, decoupled value
/// type — the caller (a future Application-layer handler) maps the real EF entity into this shape
/// before calling <see cref="PricingEvaluator.Evaluate"/>; this engine never queries a database or
/// evaluates arbitrary condition data itself, exactly as <c>ConflictEvaluator</c> never resolves
/// availability precedence itself.
/// </summary>
public sealed record CandidateAgreementRate
{
    public Guid AgreementRateId { get; }

    /// <summary>The offering this negotiated rate applies to.</summary>
    public Guid OfferingId { get; }

    /// <summary>The contact this negotiated rate was agreed with. A rate whose
    /// <see cref="ContactId"/> does not match <see cref="PricingRequest.ContactId"/> is not eligible —
    /// an agreement rate never applies to a contact it was not negotiated with.</summary>
    public Guid ContactId { get; }

    /// <summary>The fully negotiated per-unit price. When this tier wins, it is used as-is — no
    /// discount is layered on top (see <see cref="PricingEvaluator"/>).</summary>
    public decimal UnitPrice { get; }

    /// <summary>ISO 4217 currency code this rate is denominated in. Must match the request's
    /// currency to be eligible; never implicitly converted.</summary>
    public string CurrencyCode { get; }

    public DateTime EffectiveFromUtc { get; }

    /// <summary>Null means open-ended (still active).</summary>
    public DateTime? EffectiveToUtc { get; }

    public CandidateAgreementRate(
        Guid agreementRateId,
        Guid offeringId,
        Guid contactId,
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

        AgreementRateId = agreementRateId;
        OfferingId = offeringId;
        ContactId = contactId;
        UnitPrice = unitPrice;
        CurrencyCode = CurrencyPrecision.ValidateCurrencyCode(currencyCode, nameof(currencyCode));
        EffectiveFromUtc = effectiveFromUtc;
        EffectiveToUtc = effectiveToUtc;
    }
}
