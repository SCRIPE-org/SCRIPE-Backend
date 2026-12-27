using AstraFlow.Mediator;
using CatalogPricing.Application.DTOs;
using Core.Application.Abstractions;
using Core.Application.Idempotency;

namespace CatalogPricing.Application.Commands;

/// <summary>Creates one provisional, server-calculated quote. The supplied expiry is explicit
/// because the repository has no approved tenant quote-validity policy yet; no hidden TTL is
/// invented in application code.</summary>
/// <summary>
/// Represents the CalculatePriceQuoteCommand type.
/// </summary>
public sealed record CalculatePriceQuoteCommand(
    string OfferingId,
    string? SchedulableResourceId,
    string ContactId,
    int Quantity,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string CurrencyCode,
    DateTime ExpiresAtUtc,
    string IdempotencyKey = "",
    string? BranchId = null,
    string? SiteId = null,
    string? DepartmentId = null,
    string? SourceEntityTypeKey = null,
    string? SourceEntityId = null
) : ICommand<PriceQuoteResponse>, IRequireFeature, IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}
