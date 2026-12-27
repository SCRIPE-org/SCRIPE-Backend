using Core.Domain.Events;

namespace Entitlements.Domain.Events;

/// <summary>Raised when a new invoice is created.</summary>
/// <summary>
/// Represents the InvoiceCreatedEvent type.
/// </summary>
public record InvoiceCreatedEvent(
    Guid InvoiceId,
    Guid TenantId,
    decimal Total,
    string InvoiceNumber
) : DomainEvent;

/// <summary>Raised when an invoice is paid (via webhook or manual confirmation).</summary>
/// <summary>
/// Represents the InvoicePaidEvent type.
/// </summary>
public record InvoicePaidEvent(
    Guid InvoiceId,
    Guid TenantId,
    decimal Amount,
    string? GatewayTransactionId,
    string InvoiceNumber
) : DomainEvent;

/// <summary>Raised when a payment attempt fails.</summary>
/// <summary>
/// Represents the PaymentFailedEvent type.
/// </summary>
public record PaymentFailedEvent(
    Guid TenantId,
    Guid? SubscriptionId,
    string Reason,
    string? GatewayTransactionId
) : DomainEvent;

/// <summary>Raised when a subscription transitions to Active after payment.</summary>
/// <summary>
/// Represents the SubscriptionActivatedByPaymentEvent type.
/// </summary>
public record SubscriptionActivatedByPaymentEvent(
    Guid SubscriptionId,
    Guid TenantId,
    Guid EditionId,
    string? GatewaySubscriptionId
) : DomainEvent;

/// <summary>
/// Raised when a Tier 2 CustomerAccountSubscription transitions PendingPayment â†’ Active
/// after a successful Stripe Connect payment. Triggers the confirmation email
/// with PDF receipt to the end user.
/// </summary>
public record CustomerAccountSubscriptionActivatedByPaymentEvent(
    Guid CustomerAccountSubscriptionId,
    Guid CustomerAccountId,
    Guid TenantId,
    Guid TenantPlanId,
    string PaymentIntentId,
    decimal AmountPaid,
    string Currency,
    string BillingCycle
) : DomainEvent;

/// <summary>
/// Raised when a CommissionInvoice is finalized (Draft â†’ Pending) by the invoicing job.
/// Triggers an email notification to the tenant with invoice details.
/// </summary>
public record CommissionInvoiceCreatedEvent(
    Guid CommissionInvoiceId,
    Guid TenantId,
    decimal TotalCommission,
    string Currency,
    string InvoiceNumber,
    DateTime DueDate
) : DomainEvent;

/// <summary>
/// Raised when a CommissionInvoice is successfully paid (auto-charge or manual).
/// Triggers receipt email to tenant and marks all ledger entries as Paid.
/// </summary>
public record CommissionInvoicePaidEvent(
    Guid CommissionInvoiceId,
    Guid TenantId,
    decimal Amount,
    string Currency,
    string InvoiceNumber,
    string? GatewayTransactionId
) : DomainEvent;

/// <summary>
/// Raised when a CommissionInvoice becomes overdue (all retries exhausted, past DueDate).
/// Handled in Identity module: suspends tenant access until commission is paid.
/// This is the enforcement mechanism for the Post-Billing commission model.
/// </summary>
public record CommissionInvoiceOverdueEvent(
    Guid CommissionInvoiceId,
    Guid TenantId,
    decimal TotalCommission,
    string Currency,
    string InvoiceNumber,
    int FailedAttempts
) : DomainEvent;
