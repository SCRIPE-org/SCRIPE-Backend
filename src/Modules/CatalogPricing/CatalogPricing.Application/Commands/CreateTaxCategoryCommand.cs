using AstraFlow.Mediator;
using CatalogPricing.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace CatalogPricing.Application.Commands;

/// <summary>Creates a tenant-owned tax category that can be explicitly assigned to an offering.</summary>
/// <summary>
/// Represents the CreateTaxCategoryCommand type.
/// </summary>
public sealed record CreateTaxCategoryCommand(
    string Name,
    string Code,
    decimal RatePercentage,
    bool IsInclusive)
    : ICommand<TaxCategoryResponse>, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}
