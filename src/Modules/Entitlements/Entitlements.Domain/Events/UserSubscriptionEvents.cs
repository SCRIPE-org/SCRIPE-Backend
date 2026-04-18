using Core.Domain.Events;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Events;

/// <summary>Raised when a user is subscribed to a tenant plan (Tier 2).</summary>
public record UserSubscriptionCreatedEvent(
    Guid SubscriptionId,
    Guid UserId,
    Guid TenantId,
    Guid TenantPlanId,
    string PlanName,
    UserSubscriptionStatus Status
) : DomainEvent;

/// <summary>Raised when a user subscription is cancelled by an admin or the user.</summary>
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
/// Raised when a subscription's ExpiresAt is extended — either manually via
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
/// and the subscription transitions from Trial → Active status.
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
/// Stripe-ready: In Phase 10 this event will trigger Stripe proration webhook dispatch.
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
