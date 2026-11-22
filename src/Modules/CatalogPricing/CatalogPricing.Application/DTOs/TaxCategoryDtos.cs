using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Application.DTOs;

/// <summary>
/// Represents the CreateTaxCategoryRequest type.
/// </summary>
public sealed record CreateTaxCategoryRequest(
    string Name,
    string Code,
    decimal RatePercentage,
    bool IsInclusive
);

/// <summary>
/// Represents the TaxCategoryResponse type.
/// </summary>
public sealed record TaxCategoryResponse(
    string Id,
    string Name,
    string Code,
    decimal RatePercentage,
    bool IsInclusive,
    TaxCategoryStatus Status
);
