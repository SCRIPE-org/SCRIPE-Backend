namespace CatalogPricing.Domain.Entities;

/// <summary>
/// Lifecycle status of a <see cref="CatalogItem"/> — the general sellable "thing" a tenant
/// catalogs before any <see cref="Offering"/> makes it purchasable. Explicit integer values per
/// architecture rule BE-026, matching <c>ConflictReasonCode</c>'s own convention.
/// </summary>
public enum CatalogItemStatus
{
    Draft = 0,
    Active = 1,
    Retired = 2,
}
