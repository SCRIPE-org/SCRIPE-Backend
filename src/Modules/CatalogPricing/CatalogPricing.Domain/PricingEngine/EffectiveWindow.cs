namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// Shared effective-dating validation and evaluation for every candidate type that carries an
/// <c>EffectiveFromUtc</c>/<c>EffectiveToUtc</c> window (Architecture Map §8: "Agreement rate
/// changes are effective-dated"; the same effective-dating discipline is applied uniformly to
/// pricing rules, price-book entries, and discount rules in this engine so all four candidate
/// types resolve "was this active as of AsOfUtc" identically). Half-open
/// <c>[EffectiveFromUtc, EffectiveToUtc)</c>, mirroring <c>Core.Domain.Primitives.TimeInterval</c>'s
/// own half-open convention — an EffectiveToUtc instant is the first instant the row no longer
/// applies, not the last instant it still does.
/// </summary>
internal static class EffectiveWindow
{
    public static void Validate(DateTime effectiveFromUtc, DateTime? effectiveToUtc)
    {
        if (effectiveFromUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException(
                "EffectiveFromUtc must be DateTimeKind.Utc.",
                nameof(effectiveFromUtc)
            );
        if (effectiveToUtc is { Kind: not DateTimeKind.Utc })
            throw new ArgumentException(
                "EffectiveToUtc must be DateTimeKind.Utc.",
                nameof(effectiveToUtc)
            );
        if (effectiveToUtc is not null && effectiveToUtc.Value <= effectiveFromUtc)
            throw new ArgumentException(
                "EffectiveToUtc must be strictly after EffectiveFromUtc.",
                nameof(effectiveToUtc)
            );
    }

    /// <summary>True when <paramref name="asOfUtc"/> falls within
    /// <c>[effectiveFromUtc, effectiveToUtc)</c>. A null <paramref name="effectiveToUtc"/> means
    /// open-ended (still effective).</summary>
    public static bool IsEffective(
        DateTime effectiveFromUtc,
        DateTime? effectiveToUtc,
        DateTime asOfUtc
    ) => effectiveFromUtc <= asOfUtc && (effectiveToUtc is null || asOfUtc < effectiveToUtc.Value);
}
