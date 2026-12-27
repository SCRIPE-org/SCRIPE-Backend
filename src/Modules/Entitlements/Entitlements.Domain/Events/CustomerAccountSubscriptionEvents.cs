using Core.Domain.Events;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Events;

/// <summary>Raised when a user is subscribed to a tenant plan (Tier 2).</summary>
/// <summary>
/// Represents the CustomerAccountSubscriptionCreatedEvent type.
/// </summary>
public record CustomerAccountSubscriptionCreatedEvent(
    Guid SubscriptionId,
    Guid CustomerAccountId,
    Guid TenantId,
    Guid TenantPlanId,
    string PlanName,
    CustomerAccountSubscriptionStatus Status
) : DomainEvent;

/// <summary>Raised when a customer account subscription is cancelled by a user or the user.</summary>
/// <summary>
/// Represents the CustomerAccountSubscriptionCancelledEvent type.
/// </summary>
public record CustomerAccountSubscriptionCancelledEvent(
    Guid SubscriptionId,
    Guid CustomerAccountId,
    Guid TenantId,
    string PlanName
) : DomainEvent;

/// <summary>
/// Raised by <see cref="CustomerAccountSubscriptionReconciliationJob"/> when a subscription
/// passes its ExpiresAt without renewal.
/// </summary>
public record CustomerAccountSubscriptionExpiredEvent(
    Guid SubscriptionId,
    Guid CustomerAccountId,
    Guid TenantId,
    string PlanName,
    DateTime ExpiredAt
) : DomainEvent;

/// <summary>
/// Raised when a subscription's ExpiresAt is extended — either manually via
/// RenewCustomerAccountSubscriptionCommand, or automatically by the reconciliation job (AutoRenew).
/// </summary>
public record CustomerAccountSubscriptionRenewedEvent(
    Guid SubscriptionId,
    Guid CustomerAccountId,
    Guid TenantId,
    string PlanName,
    DateTime NewExpiresAt,
    bool IsAutoRenew
) : DomainEvent;

/// <summary>
/// Raised by <see cref="CustomerAccountSubscriptionReconciliationJob"/> when a trial period ends
/// and the subscription transitions from Trial â†’ Active status.
/// </summary>
public record CustomerAccountSubscriptionTrialConvertedEvent(
    Guid SubscriptionId,
    Guid CustomerAccountId,
    Guid TenantId,
    string PlanName,
    DateTime ConvertedAt
) : DomainEvent;

/// <summary>
/// Raised when a user changes (upgrades/downgrades) their plan.
/// Can be consumed by payment integration to trigger billing proration webhooks.
/// </summary>
public record CustomerAccountSubscriptionPlanChangedEvent(
    Guid OldSubscriptionId,
    Guid NewSubscriptionId,
    Guid CustomerAccountId,
    Guid TenantId,
    string OldPlanName,
    string NewPlanName,
    string? Reason
) : DomainEvent;
