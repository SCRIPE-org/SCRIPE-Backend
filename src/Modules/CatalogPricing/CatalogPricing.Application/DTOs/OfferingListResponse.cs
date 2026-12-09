namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Summary list item response for offering queries.
/// </summary>
public sealed record OfferingListResponse(
    string Id,
    string CatalogItemId,
    string Name,
    string Status,
    string DefaultCurrencyCode,
    string PricingUnit,
    decimal? ActiveUnitPrice = null,
    string? ActiveCurrencyCode = null,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SchedulableResourceId = null
);
