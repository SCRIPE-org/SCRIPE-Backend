namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// The result of <see cref="PricingEvaluator.Evaluate"/>: either the request was priced, with a
/// full explanation of what won and why, or it was rejected as unpriceable, with a full
/// explanation of what was considered and why nothing resolved (Architecture Map §8: "Reject as
/// unpriceable — NEVER silently use zero"). Construction is private; use <see cref="Priced"/> or
/// <see cref="Unpriceable"/> so <see cref="IsPriced"/> can never disagree with whether
/// <see cref="Amount"/> is populated — the same discipline <c>ConflictEvaluation</c> applies to
/// <c>IsAllowed"/>.
///
/// Carries typed sub-totals (<see cref="Subtotal"/>, <see cref="DiscountTotal"/>,
/// <see cref="RoundingAdjustment"/>) mirroring the exact typed-column list Decision Register D-19
/// specifies for the eventual <c>PriceSnapshot</c> ("currency, subtotal, discount total, tax
/// total, grand total, rounding adjustment, price book id, price book version...") so a future
/// caller can persist this result with no re-derivation. Tax total, quote id, and quote expiry are
/// out of this slice's scope (see the work-package report) and are not modelled here.
/// </summary>
public sealed record PriceCalculation
{
    public bool IsPriced { get; }

    public Guid OfferingId { get; }

    public Guid ContactId { get; }

    public string? CurrencyCode { get; }

    /// <summary>The resolved base amount (winning tier's unit price times
    /// <see cref="PricingRequest.Quantity"/>), before any discount and before rounding.</summary>
    public decimal? Subtotal { get; }

    /// <summary>Sum of every applied discount's reduction, before rounding. Zero (not null) when
    /// priced but no discount applied.</summary>
    public decimal? DiscountTotal { get; }

    /// <summary>The final rounded <see cref="Amount"/> minus the unrounded
    /// <c>Subtotal - DiscountTotal</c> — the exact effect deterministic rounding had.</summary>
    public decimal? RoundingAdjustment { get; }

    /// <summary>The final, rounded price. Never populated on an unpriceable result — there is no
    /// "0" fallback (Architecture Map §8).</summary>
    public decimal? Amount { get; }

    /// <summary>Which tier supplied the base price. Always one of <see cref="PricingTier.AgreementRate"/>,
    /// <see cref="PricingTier.PricingRule"/>, or <see cref="PricingTier.PriceBook"/> when
    /// <see cref="IsPriced"/> — never <see cref="PricingTier.DiscountRule"/> (see that enum's doc
    /// comment).</summary>
    public PricingTier? WinningTier { get; }

    /// <summary>The id of the single candidate that supplied the base price (the agreement rate,
    /// pricing rule, or price-book entry named by <see cref="WinningTier"/>). Not the discount(s)
    /// applied on top — those are identified by their own <see cref="Trace"/> entries.</summary>
    public Guid? WinningCandidateId { get; }

    public PricingRejectionReason? RejectionReason { get; }

    /// <summary>Top-level human-readable summary. Per-candidate detail is in <see cref="Trace"/>.</summary>
    public string Explanation { get; }

    /// <summary>Every candidate considered, in deterministic tier-then-priority-then-id order —
    /// independent of the order the caller supplied its candidate lists in (see
    /// <see cref="PricingEvaluator"/>'s determinism tests).</summary>
    public IReadOnlyList<PricingTraceEntry> Trace { get; }

    private PriceCalculation(
        bool isPriced,
        Guid offeringId,
        Guid contactId,
        string? currencyCode,
        decimal? subtotal,
        decimal? discountTotal,
        decimal? roundingAdjustment,
        decimal? amount,
        PricingTier? winningTier,
        Guid? winningCandidateId,
        PricingRejectionReason? rejectionReason,
        string explanation,
        IReadOnlyList<PricingTraceEntry> trace
    )
    {
        IsPriced = isPriced;
        OfferingId = offeringId;
        ContactId = contactId;
        CurrencyCode = currencyCode;
        Subtotal = subtotal;
        DiscountTotal = discountTotal;
        RoundingAdjustment = roundingAdjustment;
        Amount = amount;
        WinningTier = winningTier;
        WinningCandidateId = winningCandidateId;
        RejectionReason = rejectionReason;
        Explanation = explanation;
        Trace = trace;
    }

    public static PriceCalculation Priced(
        Guid offeringId,
        Guid contactId,
        string currencyCode,
        decimal subtotal,
        decimal discountTotal,
        decimal amount,
        PricingTier winningTier,
        Guid winningCandidateId,
        string explanation,
        IReadOnlyList<PricingTraceEntry> trace
    )
    {
        var roundingAdjustment = amount - (subtotal - discountTotal);
        return new PriceCalculation(
            isPriced: true,
            offeringId,
            contactId,
            currencyCode,
            subtotal,
            discountTotal,
            roundingAdjustment,
            amount,
            winningTier,
            winningCandidateId,
            rejectionReason: null,
            explanation,
            trace
        );
    }

    public static PriceCalculation Unpriceable(
        Guid offeringId,
        Guid contactId,
        PricingRejectionReason rejectionReason,
        string explanation,
        IReadOnlyList<PricingTraceEntry> trace
    ) =>
        new(
            isPriced: false,
            offeringId,
            contactId,
            currencyCode: null,
            subtotal: null,
            discountTotal: null,
            roundingAdjustment: null,
            amount: null,
            winningTier: null,
            winningCandidateId: null,
            rejectionReason,
            explanation,
            trace
        );
}
