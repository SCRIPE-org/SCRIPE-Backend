namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Request payload for creating a purchasable offering (generic SKU/service or branch-scoped offering).
/// </summary>
public sealed record CreateOfferingRequest(
    string? CatalogItemId,
    string Name,
    string? Description,
    string DefaultCurrencyCode,
    string PricingUnit,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? TaxCategoryId = null,
    decimal? InitialUnitPrice = null
);
