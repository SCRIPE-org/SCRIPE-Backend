using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.SuspendSubscription;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Subscriptions.SuspendSubscription;

/// <summary>Suspend a subscription (admin action). UseFallback=true auto-downgrades to fallback edition.</summary>
/// <remarks>
/// Same reasoning as <c>CancelSubscriptionCommand</c>: the only FLS restriction candidate is
/// <c>CustomRefundAmount</c>, read by the handler (and the shared <c>IFallbackDowngradeService</c>
/// path, which takes the same values as plain method parameters with no alternate mediator
/// dispatch to bypass through) only inside <c>if (request.RefundType != RefundType.None)</c>. An
/// ordinary suspension with no refund override leaves both fields at their CLR defaults and is
/// unaffected by any restriction on "subscriptions". See
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 2, handler 6.
/// </remarks>
/// <summary>
/// Represents the SuspendSubscriptionCommand type.
/// </summary>
public sealed record SuspendSubscriptionCommand(
    string TenantId,
    string Reason,
    bool UseFallback = false,
    RefundType RefundType = RefundType.None,
    decimal? CustomRefundAmount = null
)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IHasRestrictableFields,
        IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "tenant.suspended";

    /// <summary>
    /// FLS write-path enforcement resource key -- "subscriptions" (shared with
    /// <c>CancelSubscriptionCommand</c>), per the Wave 2 rollout plan for this handler.
    /// </summary>
    public string RestrictableResource => "subscriptions";
}
