using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Core.Application.Common;

namespace Entitlements.Application.Commands;

/// <summary>Batch set prices for an edition (upserts all, removes unmentioned).</summary>
public sealed record SetEditionPricesCommand(string EditionId, List<EditionPriceEntry> Prices)
    : IRequest<Result>,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["EditionPrices:"];
    public string WebhookEventType => "edition.pricing_changed";
}

/// <summary>A single price entry within a batch set command.</summary>
public sealed record EditionPriceEntry(
    Currency Currency,
    BillingCycle BillingCycle,
    decimal Amount
);

/// <summary>Set or update the cost adjustment for a tenant feature override.</summary>
public sealed record SetOverrideCostCommand(string OverrideId, decimal AmountUsd, string? Reason)
    : IRequest<Result>,
        IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Pricing:"];
}

/// <summary>Remove the cost adjustment for a tenant feature override.</summary>
public sealed record RemoveOverrideCostCommand(string OverrideId) : IRequest<Result>, IInvalidatesCache
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Pricing:"];
}

/// <summary>Change subscription billing currency. Recalculates all pricing.</summary>
public sealed record ChangeCurrencyCommand(string TenantId, Currency NewCurrency)
    : IRequest<Result>,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Subscriptions:"];
    public string WebhookEventType => "subscription.currency_changed";
}
