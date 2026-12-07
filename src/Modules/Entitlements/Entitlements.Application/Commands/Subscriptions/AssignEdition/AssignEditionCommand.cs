using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Domain.Entities;
using Entitlements.Application.Abstractions;

namespace Entitlements.Application.Commands.Subscriptions.AssignEdition;

/// <summary>Assign an edition to a tenant (first-time).</summary>
/// <summary>
/// Represents the AssignEditionCommand type.
/// </summary>
public sealed record AssignEditionCommand(
    string TenantId,
    string EditionId,
    SubscriptionType? Type,
    DateTime? EndDate,
    ExpiryBehavior ExpiryBehavior = ExpiryBehavior.Fallback,
    Currency Currency = Currency.USD,
    string? PromoCode = null,
    string? PromotionId = null,
    /// <summary>
    /// When true, skips the payment-gated flow and activates the subscription immediately.
    /// Use for admin-assisted billing, demos, or manual payment reconciliation.
    /// Default false — paid editions require checkout completion (GAP-03).
    /// </summary>
    bool SkipPayment = false,
    /// <summary>
    /// Admin-negotiated custom price for this subscription (enterprise/contact-sales deal).
    /// When set, overrides the standard edition catalog price.
    /// The subscription is stamped with IsCustomPrice = true and this amount stored.
    /// Null = use standard edition pricing.
    /// </summary>
    decimal? NegotiatedAmount = null,
    /// <summary>
    /// Currency for the negotiated amount. Null = falls back to Currency field.
    /// </summary>
    string? NegotiatedCurrency = null,
    /// <summary>
    /// Optional caller-supplied idempotency key for safe retries.
    /// </summary>
    string? IdempotencyKey = null
)
    : ICommand<string>,
        IInvalidatesCache,
        IRequireFeature,
        IWebhookEmitter,
        Core.Application.Idempotency.IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string RequiredFeatureName => "Entitlements.Subscriptions.Enabled";
    public string WebhookEventType => "subscription.created";
}
