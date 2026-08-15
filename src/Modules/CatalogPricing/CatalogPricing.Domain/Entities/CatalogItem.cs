using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// The general sellable "thing" a tenant catalogs (Architecture Map §4.3) — e.g. "Court Rental",
/// "Personal Training Session". A <see cref="CatalogItem"/> is not itself priced or bookable; it
/// becomes purchasable only once one or more <see cref="Offering"/> rows are published against it.
/// This split mirrors <c>FacilityResourceProfile</c> (what the thing IS) versus
/// <c>SchedulableResource</c> (what the thing DOES) in the sibling modules — here, "what is
/// cataloged" versus "what is sold".
/// </summary>
public class CatalogItem : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Operator-facing display name, e.g. "5-a-side Football Pitch Rental".</summary>
    public string Name { get; set; } = null!;

    /// <summary>Short catalog code (SKU-like). Unique per tenant.</summary>
    public string Code { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>Free-text grouping label (e.g. "Facility Rental", "Coaching"). Deliberately not a
    /// separate taxonomy aggregate — no journey in the required reading justifies one yet.</summary>
    public string? Category { get; set; }

    public CatalogItemStatus Status { get; set; } = CatalogItemStatus.Draft;
}
