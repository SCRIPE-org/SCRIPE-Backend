using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// A tax rate/class applicable to offerings (Architecture Map §4.3). Not modeled by the sibling
/// pure pricing-precedence engine (<c>CatalogPricing.Domain.PricingEngine</c> has no
/// <c>CandidateTaxCategory</c> type — tax application is a later step in the Architecture Map §8
/// formula, "... + Taxes ...", out of that work package's evaluated scope too). Applying a
/// <see cref="TaxCategory"/> to a specific offering/quote is future Application-layer work; this
/// entity only defines the rate.
/// </summary>
public class TaxCategory : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string Name { get; set; } = null!;

    /// <summary>Short code. Unique per tenant.</summary>
    public string Code { get; set; } = null!;

    /// <summary>Fraction in [0, 1] (e.g. 0.14 = 14% VAT).</summary>
    public decimal RatePercentage { get; set; }

    /// <summary>True when offering prices already include this tax (tax-inclusive pricing); false
    /// when the tax is added on top (tax-exclusive pricing).</summary>
    public bool IsInclusive { get; set; }

    public TaxCategoryStatus Status { get; set; } = TaxCategoryStatus.Active;
}
