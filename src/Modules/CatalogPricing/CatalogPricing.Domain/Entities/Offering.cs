using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// A concrete, priceable, purchasable configuration of a <see cref="CatalogItem"/> (Architecture
/// Map §4.3). This is the id every pricing candidate in <c>CatalogPricing.Domain.PricingEngine</c>
/// carries as <c>OfferingId</c> — <see cref="PriceEntry"/>, <see cref="PricingRule"/>,
/// <see cref="CustomerAgreementRate"/>, and <see cref="DiscountRule"/> all reference this same-module
/// aggregate by id (ordinary FK, no navigation back — matches
/// <c>Reservation.ResourceId</c>'s own same-module-reference precedent).
/// </summary>
public class Offering : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the catalog item this offering makes purchasable.</summary>
    public Guid CatalogItemId { get; set; }

    public string Name { get; set; } = null!;

    public string? Description { get; set; }

    public OfferingStatus Status { get; set; } = OfferingStatus.Draft;

    public DateTime? PublishedAtUtc { get; set; }

    public DateTime? RetiredAtUtc { get; set; }

    /// <summary>ISO 4217 currency this offering's prices are denominated in by default. A quote
    /// requested in a different currency finds no eligible candidate (Architecture Map §8:
    /// "decimal + explicit ISO currency" — never implicitly converted).</summary>
    public string DefaultCurrencyCode { get; set; } = null!;

    /// <summary>Optional same-module tax category. Null means this offering has no configured
    /// tax treatment; a quote then reports zero tax explicitly rather than inferring a country or
    /// rate.</summary>
    public Guid? TaxCategoryId { get; set; }

    /// <summary>The billable unit convention (Architecture Map §8's <c>PricingRequest.Quantity</c>
    /// input is resolved against this).</summary>
    public PricingUnit PricingUnit { get; set; } = PricingUnit.PerHour;

    /// <summary>Optional primary OrganizationCore branch ownership (plain scalar Id, zero cross-module FK).</summary>
    public Guid? BranchId { get; set; }

    /// <summary>Optional OrganizationCore site ownership (plain scalar Id, zero cross-module FK).</summary>
    public Guid? SiteId { get; set; }

    /// <summary>Optional OrganizationCore department ownership (plain scalar Id, zero cross-module FK).</summary>
    public Guid? DepartmentId { get; set; }
}
