using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// A single offering's price within a <see cref="PriceBookVersion"/> (Architecture Map §4.3).
/// Mirrors <c>CandidatePriceBook</c> in <c>CatalogPricing.Domain.PricingEngine</c> — Tier 4
/// (lowest-priced tier, Architecture Map §8 precedence step 5, "Default offering price"), used only
/// when no agreement rate and no matched <see cref="PricingRule"/> applies.
/// </summary>
public class PriceEntry : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the price book version this entry belongs to. The owning
    /// <c>PriceBookId</c> is reached by joining through the version — deliberately not duplicated
    /// here (normalized; the version is the true owner).</summary>
    public Guid PriceBookVersionId { get; set; }

    /// <summary>Same-module reference to the offering this price applies to.</summary>
    public Guid OfferingId { get; set; }

    /// <summary>Breaks ties when more than one price book could apply to the same offering (e.g. a
    /// tenant-default book and a more specific site-scoped book) — higher wins. Matches
    /// <c>CandidatePriceBook.Priority</c>'s exact semantics.</summary>
    public int Priority { get; set; }

    public decimal UnitPrice { get; set; }

    /// <summary>ISO 4217 currency this price is denominated in.</summary>
    public string CurrencyCode { get; set; } = null!;
}
