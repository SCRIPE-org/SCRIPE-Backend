namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Request payload for creating a purchasable offering.
/// </summary>
public sealed record CreateOfferingRequest(
    string CatalogItemId,
    string Name,
    string? Description,
    string DefaultCurrencyCode,
    string PricingUnit
);
