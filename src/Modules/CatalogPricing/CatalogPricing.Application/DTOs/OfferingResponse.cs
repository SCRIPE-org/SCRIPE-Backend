namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Detailed response payload for a purchasable offering.
/// </summary>
public sealed record OfferingResponse(
    string Id,
    string CatalogItemId,
    string Name,
    string? Description,
    string Status,
    string DefaultCurrencyCode,
    string PricingUnit,
    DateTime? PublishedAtUtc,
    DateTime? RetiredAtUtc,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    decimal? ActiveUnitPrice = null,
    string? ActiveCurrencyCode = null,
    string? TaxCategoryId = null,
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SchedulableResourceId = null
);
