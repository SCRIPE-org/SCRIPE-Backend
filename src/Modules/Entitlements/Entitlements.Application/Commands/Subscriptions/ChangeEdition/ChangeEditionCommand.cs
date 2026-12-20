using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.ChangeEdition;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Subscriptions.ChangeEdition;

/// <summary>Change a tenant's base edition to a different one.</summary>
/// <summary>
/// Represents the ChangeEditionCommand type.
/// </summary>
public sealed record ChangeEditionCommand(
    string TenantId,
    string NewEditionId,
    SubscriptionType NewType,
    ExpiryBehavior ExpiryBehavior = ExpiryBehavior.Fallback, // G3: configurable expiry behavior
    Currency? Currency = null,
    string? PromoCode = null,
    string? PromotionId = null,
    /// <summary>
    /// When true, skips the payment-gated flow and activates the subscription immediately.
    /// Use for admin-assisted billing, demos, or manual payment reconciliation.
    /// Default false — paid editions require checkout completion.
    /// </summary>
    bool SkipPayment = false
)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitterDynamic,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public byte[]? RowVersion { get; set; }
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];

    // Upgrade vs downgrade is determined by handler at runtime — default to "upgraded"
    // The handler can override via direct DispatchAsync if needed
    public string ResolveWebhookEventType() => "subscription.upgraded";
}
