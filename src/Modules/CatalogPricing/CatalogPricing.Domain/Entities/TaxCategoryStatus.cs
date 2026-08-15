namespace CatalogPricing.Domain.Entities;

/// <summary>Lifecycle status of a <see cref="TaxCategory"/>. Explicit integer values per
/// architecture rule BE-026.</summary>
public enum TaxCategoryStatus
{
    Active = 0,
    Archived = 1,
}
