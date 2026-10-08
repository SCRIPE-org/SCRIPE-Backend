using Core.Domain.Events;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Events;

/// <summary>Raised when a user is subscribed to a tenant plan (Tier 2).</summary>
/// <summary>
/// Represents the UserSubscriptionCreatedEvent type.
/// </summary>
public record UserSubscriptionCreatedEvent(
    Guid SubscriptionId,
    Guid UserId,
    Guid TenantId,
    Guid TenantPlanId,
    string PlanName,
    UserSubscriptionStatus Status
) : DomainEvent;

/// <summary>Raised when a user subscription is cancelled by an admin or the user.</summary>
/// <summary>
/// Represents the UserSubscriptionCancelledEvent type.
/// </summary>
public record UserSubscriptionCancelledEvent(
    Guid SubscriptionId,
    Guid UserId,
    Guid TenantId,
    string PlanName
) : DomainEvent;

/// <summary>
/// Raised by <see cref="UserSubscriptionReconciliationJob"/> when a subscription
/// passes its ExpiresAt without renewal.
/// </summary>
public record UserSubscriptionExpiredEvent(
    Guid SubscriptionId,
    Guid UserId,
    Guid TenantId,
    string PlanName,
    DateTime ExpiredAt
) : DomainEvent;

/// <summary>
/// Raised when a subscription's ExpiresAt is extended â€” either manually via
/// RenewUserSubscriptionCommand, or automatically by the reconciliation job (AutoRenew).
/// </summary>
public record UserSubscriptionRenewedEvent(
    Guid SubscriptionId,
    Guid UserId,
    Guid TenantId,
    string PlanName,
    DateTime NewExpiresAt,
    bool IsAutoRenew
) : DomainEvent;

/// <summary>
/// Raised by <see cref="UserSubscriptionReconciliationJob"/> when a trial period ends
/// and the subscription transitions from Trial â†’ Active status.
/// </summary>
public record UserSubscriptionTrialConvertedEvent(
    Guid SubscriptionId,
    Guid UserId,
    Guid TenantId,
    string PlanName,
    DateTime ConvertedAt
) : DomainEvent;

/// <summary>
/// Raised when a user changes (upgrades/downgrades) their plan.
/// Can be consumed by payment integration to trigger billing proration webhooks.
/// </summary>
public record UserSubscriptionPlanChangedEvent(
    Guid OldSubscriptionId,
    Guid NewSubscriptionId,
    Guid UserId,
    Guid TenantId,
    string OldPlanName,
    string NewPlanName,
    string? Reason
) : DomainEvent;
