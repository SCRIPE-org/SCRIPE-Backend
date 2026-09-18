using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// An immutable-once-published, effective-dated version of a <see cref="PriceBook"/> (Architecture
/// Map §4.3). Mirrors <c>CandidatePriceBook</c>'s own effective-dating pair in
/// <c>CatalogPricing.Domain.PricingEngine</c> — a future Application-layer handler resolves which
/// version is effective as of a given instant and maps its <see cref="PriceEntry"/> rows into
/// candidates for <c>PricingEvaluator.Evaluate</c>. This entity does not enforce immutability itself
/// (no domain events/guards in this work package, per its explicitly Domain-and-persistence-only
/// scope) — the later command work package that publishes versions is responsible for refusing to
/// mutate a <see cref="PriceBookVersionStatus.Published"/> row.
/// </summary>
public class PriceBookVersion : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the owning price book.</summary>
    public Guid PriceBookId { get; set; }

    /// <summary>Monotonically increasing per <see cref="PriceBookId"/>, assigned at creation.</summary>
    public int VersionNumber { get; set; }

    public PriceBookVersionStatus Status { get; set; } = PriceBookVersionStatus.Draft;

    /// <summary>Half-open effective window start (UTC) — matches the pricing engine's own
    /// half-open <c>EffectiveWindow</c> convention.</summary>
    public DateTime EffectiveFromUtc { get; set; }

    /// <summary>Null means open-ended (still effective once published).</summary>
    public DateTime? EffectiveToUtc { get; set; }

    public DateTime? PublishedAtUtc { get; set; }

    /// <summary>Idempotency key for the explicit resource-price authoring operation, when this
    /// version was authored through that workflow. Historic versions remain null.</summary>
    public string? ConfigurationIdempotencyKey { get; set; }
}
