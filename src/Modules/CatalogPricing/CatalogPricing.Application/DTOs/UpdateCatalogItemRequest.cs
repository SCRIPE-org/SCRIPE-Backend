namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Request payload for updating an existing catalog item.
/// </summary>
public sealed record UpdateCatalogItemRequest(
    string Name,
    string? Description,
    string? Category,
    byte[]? RowVersion = null
);
