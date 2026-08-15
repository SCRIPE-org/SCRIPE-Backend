namespace CatalogPricing.Domain.Entities;

/// <summary>
/// Lifecycle status of a <see cref="PriceBook"/> itself (distinct from the publication status of
/// its individual <see cref="PriceBookVersion"/> rows). Explicit integer values per architecture
/// rule BE-026.
/// </summary>
public enum PriceBookStatus
{
    Active = 0,
    Archived = 1,
}
