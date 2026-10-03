using AstraFlow.Mediator;
using CatalogPricing.Application.DTOs;
using Core.Application.Abstractions;

namespace CatalogPricing.Application.Commands;

/// <summary>Creates a tenant-owned tax category that can be explicitly assigned to an offering.</summary>
public sealed record CreateTaxCategoryCommand(
    string Name,
    string Code,
    decimal RatePercentage,
    bool IsInclusive)
    : ICommand<TaxCategoryResponse>, IRequireFeature
{
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}
