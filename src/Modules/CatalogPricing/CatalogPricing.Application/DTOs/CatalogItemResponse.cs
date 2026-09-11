namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Detailed response payload for a catalog item.
/// </summary>
public sealed record CatalogItemResponse(
    string Id,
    string Name,
    string Code,
    string? Description,
    string? Category,
    string Status,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
