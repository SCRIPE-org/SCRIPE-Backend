namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// One candidate's fate during evaluation — matched-and-applied, matched-but-superseded, or
/// structurally ineligible — with a human-readable reason. Decision Register D-19 requires the
/// eventual <c>PriceSnapshot</c> to carry "candidate books, matched base entry, applied rules in
/// priority order, rejected rules with reasons" as a structured trace; this is that structure at
/// the pure-calculation level, ready for a future caller to persist verbatim (this engine does not
/// write to any <c>PriceSnapshot</c> table itself — that is a later work package).
/// </summary>
public sealed record PricingTraceEntry
{
    public PricingTier Tier { get; }

    public Guid CandidateId { get; }

    /// <summary>True when this candidate contributed to the final <see cref="PriceCalculation.Amount"/>
    /// — the single winning base candidate, or a discount that was part of the applied stack.</summary>
    public bool Applied { get; }

    /// <summary>Human-readable explanation naming the specific reason, e.g. "expired as of
    /// AsOfUtc", "currency mismatch (candidate EUR, requested USD)", "superseded by
    /// higher-priority pricing rule" — never a generic "rejected" string.</summary>
    public string Reason { get; }

    /// <summary>For an applied base-tier candidate: its unit price. For an applied discount: the
    /// amount it reduced the running total by (a positive number). Null for a candidate that was
    /// never evaluated far enough to produce a number (e.g. offering/currency mismatch).</summary>
    public decimal? Amount { get; }

    public PricingTraceEntry(
        PricingTier tier,
        Guid candidateId,
        bool applied,
        string reason,
        decimal? amount = null
    )
    {
        Tier = tier;
        CandidateId = candidateId;
        Applied = applied;
        Reason = string.IsNullOrWhiteSpace(reason)
            ? throw new ArgumentException(
                "A trace entry must carry a specific reason.",
                nameof(reason)
            )
            : reason;
        Amount = amount;
    }
}
