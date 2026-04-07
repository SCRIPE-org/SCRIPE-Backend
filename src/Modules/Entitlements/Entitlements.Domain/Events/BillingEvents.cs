using Core.Domain.Enums;
using MediatR;

namespace Entitlements.Domain.Events;

// ═══════════════════════════════════════════════════════════════
// Tier 1 Events — Platform → Tenant Subscription Lifecycle
// ═══════════════════════════════════════════════════════════════

/// <summary>Raised when a tenant subscription becomes active (new or reactivated).</summary>
public record SubscriptionActivatedEvent(
    Guid TenantId,
    Guid SubscriptionId,
    Guid EditionId) : INotification;

/// <summary>Raised when a tenant starts a trial period.</summary>
public record SubscriptionTrialStartedEvent(
    Guid TenantId,
    Guid SubscriptionId,
    DateTime TrialEndsAt) : INotification;

/// <summary>Raised when a subscription enters past-due status (payment failed).</summary>
public record SubscriptionPastDueEvent(
    Guid TenantId,
    Guid SubscriptionId,
    int DunningDay,
    string? FailureReason) : INotification;

/// <summary>Raised when a subscription is suspended due to non-payment.</summary>
public record SubscriptionSuspendedEvent(
    Guid TenantId,
    Guid SubscriptionId,
    string Reason) : INotification;

/// <summary>Raised when a subscription is canceled (by user, admin, or system).</summary>
public record SubscriptionCanceledEvent(
    Guid TenantId,
    Guid SubscriptionId,
    string Reason,
    bool ImmediateEffect) : INotification;

/// <summary>Raised when a subscription is renewed for a new billing period.</summary>
public record SubscriptionRenewedEvent(
    Guid TenantId,
    Guid SubscriptionId,
    DateTime NewPeriodEnd) : INotification;

/// <summary>Raised when a subscription is upgraded or downgraded.</summary>
public record SubscriptionPlanChangedEvent(
    Guid TenantId,
    Guid SubscriptionId,
    Guid OldEditionId,
    Guid NewEditionId,
    bool IsUpgrade) : INotification;

// ═══════════════════════════════════════════════════════════════
// Payment Events
// ═══════════════════════════════════════════════════════════════

/// <summary>Raised when a payment is successfully collected.</summary>
public record PaymentSucceededEvent(
    Guid TenantId,
    string PaymentIntentId,
    decimal Amount,
    Currency Currency,
    string? InvoiceId) : INotification;

/// <summary>Raised when a payment attempt fails.</summary>
public record PaymentFailedEvent(
    Guid TenantId,
    string PaymentIntentId,
    string FailureReason,
    int AttemptNumber) : INotification;

/// <summary>Raised when a refund is processed.</summary>
public record RefundProcessedEvent(
    Guid TenantId,
    string RefundId,
    decimal Amount,
    Currency Currency,
    string Reason) : INotification;

/// <summary>Raised when a payment dispute/chargeback is received.</summary>
public record DisputeCreatedEvent(
    Guid TenantId,
    string DisputeId,
    string ChargeId,
    decimal Amount,
    Currency Currency,
    string Reason) : INotification;

// ═══════════════════════════════════════════════════════════════
// Invoice Events
// ═══════════════════════════════════════════════════════════════

/// <summary>Raised when a new invoice is generated.</summary>
public record InvoiceGeneratedEvent(
    Guid TenantId,
    Guid InvoiceId,
    string InvoiceNumber,
    decimal TotalAmount,
    Currency Currency) : INotification;

/// <summary>Raised when an invoice is paid.</summary>
public record InvoicePaidEvent(
    Guid TenantId,
    Guid InvoiceId,
    string InvoiceNumber) : INotification;

/// <summary>Raised when an invoice becomes overdue.</summary>
public record InvoiceOverdueEvent(
    Guid TenantId,
    Guid InvoiceId,
    string InvoiceNumber,
    decimal TotalAmount,
    string Currency) : INotification;

// ═══════════════════════════════════════════════════════════════
// Tier 2 Events — Tenant → End-User Subscription Lifecycle
// ═══════════════════════════════════════════════════════════════

/// <summary>Raised when a user is assigned to a plan (admin or self-service).</summary>
public record UserPlanAssignedEvent(
    Guid TenantId,
    Guid UserId,
    Guid TenantPlanId,
    string PlanName,
    string AssignmentSource) : INotification;  // "AdminAssigned", "SelfService", "AutoDefault"

/// <summary>Raised when a user upgrades/downgrades their plan.</summary>
public record UserPlanChangedEvent(
    Guid TenantId,
    Guid UserId,
    Guid OldPlanId,
    Guid NewPlanId,
    string OldPlanName,
    string NewPlanName,
    bool IsUpgrade) : INotification;

/// <summary>Raised when a user's plan subscription is canceled.</summary>
public record UserPlanCanceledEvent(
    Guid TenantId,
    Guid UserId,
    Guid TenantPlanId,
    string Reason) : INotification;

/// <summary>Raised when an end-user payment is received via Stripe Connect.</summary>
public record UserPaymentReceivedEvent(
    Guid TenantId,
    Guid UserId,
    decimal GrossAmount,
    decimal PlatformFee,
    decimal NetToTenant,
    Currency Currency) : INotification;

/// <summary>Raised when a per-user feature override is created or updated.</summary>
public record UserFeatureOverrideChangedEvent(
    Guid TenantId,
    Guid UserId,
    string FeatureKey,
    string OldValue,
    string NewValue,
    Guid ChangedByAdminId) : INotification;

// ═══════════════════════════════════════════════════════════════
// Stripe Connect Events
// ═══════════════════════════════════════════════════════════════

/// <summary>Raised when a tenant's Stripe Connected Account becomes active.</summary>
public record ConnectedAccountActivatedEvent(
    Guid TenantId,
    string StripeAccountId) : INotification;

/// <summary>Raised when a tenant's Stripe Connected Account is deactivated.</summary>
public record ConnectedAccountDeactivatedEvent(
    Guid TenantId,
    string StripeAccountId,
    string Reason) : INotification;

/// <summary>Raised when a payout to a tenant's bank account completes.</summary>
public record PayoutCompletedEvent(
    Guid TenantId,
    string PayoutId,
    decimal Amount,
    Currency Currency,
    DateTime ArrivalDate) : INotification;

/// <summary>Raised when a payout to a tenant's bank account fails.</summary>
public record PayoutFailedEvent(
    Guid TenantId,
    string PayoutId,
    decimal Amount,
    Currency Currency,
    string FailureReason) : INotification;
