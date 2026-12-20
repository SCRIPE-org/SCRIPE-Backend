using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Pricing.ChangeCurrency;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Pricing.ChangeCurrency;

/// <summary>Change subscription billing currency. Recalculates all pricing.</summary>
/// <summary>
/// Represents the ChangeCurrencyCommand type.
/// </summary>
public sealed record ChangeCurrencyCommand(string TenantId, Currency NewCurrency)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:"];
    public string WebhookEventType => "subscription.currency_changed";
}
