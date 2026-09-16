namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Request payload for creating a new catalog item.
/// </summary>
public sealed record CreateCatalogItemRequest(
    string Name,
    string Code,
    string? Description,
    string? Category
);
