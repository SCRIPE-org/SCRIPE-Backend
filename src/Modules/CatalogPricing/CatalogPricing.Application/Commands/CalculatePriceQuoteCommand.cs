using AstraFlow.Mediator;
using CatalogPricing.Application.DTOs;
using Core.Application.Abstractions;

namespace CatalogPricing.Application.Commands;

/// <summary>Creates one provisional, server-calculated quote. The supplied expiry is explicit
/// because the repository has no approved tenant quote-validity policy yet; no hidden TTL is
/// invented in application code.</summary>
/// <summary>
/// Represents the CalculatePriceQuoteCommand type.
/// </summary>
public sealed record CalculatePriceQuoteCommand(
    string OfferingId,
    string SchedulableResourceId,
    string PartyId,
    int Quantity,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string CurrencyCode,
    DateTime ExpiresAtUtc,
    string IdempotencyKey)
    : ICommand<PriceQuoteResponse>, IRequireFeature
{
    public string RequiredFeatureName => "CatalogPricing.Enabled";
}
