using AstraFlow.Mediator;
using CatalogPricing.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CatalogPricing.Application.Commands;

/// <summary>
/// Creates the initial published rental offering/price or replaces its active standard price with
/// a new immutable price book. It is deliberately a guided operational command, not generic CRUD.
/// </summary>
public sealed record ConfigureResourceRentalPriceCommand(
    string SchedulableResourceId,
    string DisplayName,
    string CurrencyCode,
    decimal UnitPrice,
    DateTime EffectiveFromUtc,
    int? MinDurationMinutes,
    int? MaxDurationMinutes,
    int? IncrementMinutes,
    string? TaxCategoryId,
    string IdempotencyKey = ""
)
    : ICommand<ResourceRentalPriceConfigurationResponse>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CatalogPricing.Enabled";
    public string[] CachePrefixesToInvalidate => ["CatalogPricing:", "PriceQuotes:"];
}
