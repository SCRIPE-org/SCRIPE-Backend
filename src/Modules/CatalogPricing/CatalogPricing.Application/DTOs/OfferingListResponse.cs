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
    string PricingUnit
);
