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
    DateTime? ModifiedAt
);
