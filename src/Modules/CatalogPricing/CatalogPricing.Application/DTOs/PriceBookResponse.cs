namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Detailed response payload for a price book.
/// </summary>
public sealed record PriceBookResponse(
    string Id,
    string Name,
    string? Description,
    string Status,
    bool IsDefault,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
