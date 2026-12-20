using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.CancelSubscription;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Commands.Subscriptions.CancelSubscription;

/// <summary>Cancel a subscription. UseFallback=true auto-downgrades to fallback edition.</summary>
/// <remarks>
/// The only FLS restriction candidate is <c>CustomRefundAmount</c>. The handler (and the
/// <c>IFallbackDowngradeService</c> path <c>UseFallback=true</c> takes, which receives the same
/// <see cref="RefundType"/>/<see cref="CustomRefundAmount"/> values as plain method parameters --
/// not a separate mediator dispatch, so there is no alternate code path that could bypass this
/// check) only reads it inside <c>if (request.RefundType != RefundType.None)</c>; an ordinary
/// cancellation with no refund override leaves both fields at their CLR defaults
/// (<see cref="RefundType.None"/> / <c>null</c>) and is unaffected by any restriction on
/// "subscriptions". A restricted admin can still cancel normally -- they are blocked only from
/// also attaching a custom refund override in the same call. See
/// <c>SCRIPE_FieldLevelSecurity_Tier2_Rollout_Plan_2026-08-27.md</c> Wave 2, handler 5.
/// </remarks>
/// <summary>
/// Represents the CancelSubscriptionCommand type.
/// </summary>
public sealed record CancelSubscriptionCommand(
    string TenantId,
    string? Reason,
    bool UseFallback = false,
    RefundType RefundType = RefundType.None,
    decimal? CustomRefundAmount = null,
    string? IdempotencyKey = null
)
    : ICommand,
        IInvalidatesCache,
        IWebhookEmitter,
        IHasRestrictableFields,
        Core.Application.Idempotency.IIdempotentCommand,
        IPlatformEntitlementsRlsRequest
{
    string IPlatformEntitlementsRlsRequest.RequiredPlatformPermission => "subscriptions.assign";
    bool IPlatformEntitlementsRlsRequest.AllowDuringDrillDown => true;

    public string? IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string[] CachePrefixesToInvalidate => ["Subscriptions:", "Features:"];
    public string WebhookEventType => "subscription.cancelled";

    /// <summary>
    /// FLS write-path enforcement resource key -- "subscriptions" (shared with
    /// <c>SuspendSubscriptionCommand</c>), per the Wave 2 rollout plan for this handler.
    /// </summary>
    public string RestrictableResource => "subscriptions";
}
