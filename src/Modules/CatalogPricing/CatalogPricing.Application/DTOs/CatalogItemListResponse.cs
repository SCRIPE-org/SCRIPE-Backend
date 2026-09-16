namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Summary list item response for catalog item queries.
/// </summary>
public sealed record CatalogItemListResponse(
    string Id,
    string Name,
    string Code,
    string? Category,
    string Status
);
