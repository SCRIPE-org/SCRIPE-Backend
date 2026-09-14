namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Request payload for updating a purchasable offering.
/// </summary>
public sealed record UpdateOfferingRequest(
    string Name,
    string? Description,
    string DefaultCurrencyCode,
    string PricingUnit,
    byte[]? RowVersion = null
);
