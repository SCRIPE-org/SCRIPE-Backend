using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Application.DTOs;

public sealed record CreateTaxCategoryRequest(
    string Name,
    string Code,
    decimal RatePercentage,
    bool IsInclusive);

public sealed record TaxCategoryResponse(
    string Id,
    string Name,
    string Code,
    decimal RatePercentage,
    bool IsInclusive,
    TaxCategoryStatus Status);
