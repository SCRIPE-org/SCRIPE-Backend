namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// What is being priced (Wave 2B Implementation Master Plan §5, Slice C). Fresh, decoupled
/// value type — not tied to any EF entity a sibling agent's <c>CatalogPricing.Domain/Entities</c>
/// / <c>Interfaces</c> or <c>ResourceSchedulingBooking</c> owns. A future Application-layer
/// handler (<c>IPriceQuoteCalculator</c>, Architecture Map §5.3) maps real aggregates into this
/// shape before calling <see cref="PricingEvaluator.Evaluate"/>, exactly as
/// <c>ResourceSchedulingBooking.Domain.ConflictEngine.AllocationRequest</c> is the fresh contract
/// a caller builds from real bookings before calling <c>ConflictEvaluator.Evaluate</c>.
/// </summary>
public sealed record PricingRequest
{
    /// <summary>The offering being priced (Architecture Map §4.3 <c>Offering</c> /
    /// <c>ResourceRentalOffering</c>).</summary>
    public Guid OfferingId { get; }

    /// <summary>The customer/party the price is being calculated for (PartyKernel
    /// <c>PartyId</c> — referenced by id only, per Architecture Map §5).</summary>
    public Guid PartyId { get; }

    /// <summary>The billable unit count the caller has already resolved (participants,
    /// sessions, or whatever the offering's own unit convention is). <see cref="PricingEvaluator"/>
    /// multiplies a resolved unit price by this value; it does not itself derive a unit count from
    /// <see cref="Interval"/> — duration-based rate curves are a future work package's concern
    /// (see the work-package report's scope note).</summary>
    public int Quantity { get; }

    /// <summary>The half-open UTC interval being booked. Carried for trace/explanation
    /// completeness and for a future work package's duration-aware pricing; the precedence,
    /// stacking, and rounding logic in this slice does not itself branch on duration.</summary>
    public TimeInterval Interval { get; }

    /// <summary>Requested ISO 4217 currency code (explicit, validated — never inferred).
    /// A candidate priced in a different currency is never implicitly converted; it is simply
    /// not eligible (Architecture Map §8: "decimal + explicit ISO currency").</summary>
    public string CurrencyCode { get; }

    /// <summary>The instant used to resolve effective-dated candidates (agreement rates, pricing
    /// rules, price book entries, discount rules). Never <see cref="DateTime.UtcNow"/> read
    /// internally — pure functions in this codebase always take the clock as an explicit input
    /// (matching <c>IDateTimeProvider</c> being injected everywhere else), so the same request
    /// replayed later reproduces the same historical price instead of silently drifting.</summary>
    public DateTime AsOfUtc { get; }

    public PricingRequest(
        Guid offeringId,
        Guid partyId,
        int quantity,
        TimeInterval interval,
        string currencyCode,
        DateTime asOfUtc)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        if (asOfUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("AsOfUtc must be DateTimeKind.Utc.", nameof(asOfUtc));

        OfferingId = offeringId;
        PartyId = partyId;
        Quantity = quantity;
        Interval = interval;
        CurrencyCode = CurrencyPrecision.ValidateCurrencyCode(currencyCode, nameof(currencyCode));
        AsOfUtc = asOfUtc;
    }
}
