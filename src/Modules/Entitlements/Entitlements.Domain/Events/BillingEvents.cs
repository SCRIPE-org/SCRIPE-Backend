using Core.Domain.Events;

namespace Entitlements.Domain.Events;

/// <summary>Raised when a new invoice is created.</summary>
public record InvoiceCreatedEvent(
    Guid InvoiceId,
    Guid TenantId,
    decimal Total,
    string InvoiceNumber
) : DomainEvent;

/// <summary>Raised when an invoice is paid (via webhook or manual confirmation).</summary>
public record InvoicePaidEvent(
    Guid InvoiceId,
    Guid TenantId,
    decimal Amount,
    string? GatewayTransactionId,
    string InvoiceNumber
) : DomainEvent;

/// <summary>Raised when a payment attempt fails.</summary>
public record PaymentFailedEvent(
    Guid TenantId,
    Guid? SubscriptionId,
    string Reason,
    string? GatewayTransactionId
) : DomainEvent;

/// <summary>Raised when a subscription transitions to Active after payment.</summary>
public record SubscriptionActivatedByPaymentEvent(
    Guid SubscriptionId,
    Guid TenantId,
    Guid EditionId,
    string? GatewaySubscriptionId
) : DomainEvent;

/// <summary>
/// Raised when a Tier 2 UserSubscription transitions PendingPayment → Active
/// after a successful Stripe Connect payment. Triggers the confirmation email
/// with PDF receipt to the end user.
/// </summary>
public record UserSubscriptionActivatedByPaymentEvent(
    Guid UserSubscriptionId,
    Guid UserId,
    Guid TenantId,
    Guid TenantPlanId,
    string PaymentIntentId,
    decimal AmountPaid,
    string Currency,
    string BillingCycle
) : DomainEvent;
