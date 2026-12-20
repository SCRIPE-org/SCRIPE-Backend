using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.ResumeSubscription;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Subscriptions.ResumeSubscription;

/// <summary>Resume a previously suspended subscription, or restore from a downgraded fallback plan.</summary>
/// <summary>
/// Represents the ResumeSubscriptionCommand type.
/// </summary>
public sealed record ResumeSubscriptionCommand(
    string TenantId,
    SubscriptionType? OverrideType = null
)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.activated";
}
