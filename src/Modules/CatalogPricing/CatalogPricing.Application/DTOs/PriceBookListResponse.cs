namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Summary list item response for price book queries.
/// </summary>
public sealed record PriceBookListResponse(
    string Id,
    string Name,
    string Status,
    bool IsDefault
);
