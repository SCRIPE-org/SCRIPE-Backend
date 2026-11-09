using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Application.Commands.Subscriptions.CancelSubscription;
using Entitlements.Application.Commands.Subscriptions.SuspendSubscription;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Encapsulates the "Downgrade to Fallback Edition" workflow used by both
/// SuspendSubscriptionCommandHandler and CancelSubscriptionCommandHandler.
///
/// When a paid subscription is suspended or canceled and the current edition
/// has a FallbackEditionId configured, this service:
///   1. Cancels the current subscription (with optional refund)
///   2. Soft-deletes tenant feature overrides
///   3. Creates a new Lifetime subscription on the fallback edition
///   4. Publishes SubscriptionChangedEvent for permission sync
///
/// Returns Success if downgrade was performed, or Fail if no valid fallback exists.
/// Callers should fall through to normal suspend/cancel when this returns a failure.
/// </summary>
public interface IFallbackDowngradeService
{
    /// <summary>
    /// Attempt to downgrade a tenant's subscription to its edition's fallback plan.
    /// </summary>
    /// <param name="subscription">The current (untracked) subscription to downgrade FROM.</param>
    /// <param name="tenantId">Decrypted tenant ID.</param>
    /// <param name="refundType">Refund type to apply to the original subscription.</param>
    /// <param name="customRefundAmount">Custom refund amount (only used when RefundType is Custom).</param>
    /// <param name="reason">Admin-provided reason for the action.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success if downgrade was performed; Fail if no valid fallback exists.</returns>
    Task<Result> TryDowngradeToFallbackAsync(
        TenantSubscription subscription,
        Guid tenantId,
        RefundType refundType,
        decimal? customRefundAmount,
        string? reason,
        CancellationToken ct
    );
}
