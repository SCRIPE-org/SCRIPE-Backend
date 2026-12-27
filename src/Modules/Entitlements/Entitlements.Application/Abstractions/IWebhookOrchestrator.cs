using Core.Application.Common;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Centralised post-verification webhook processing pipeline.
/// All payment gateways (Stripe, PayPal, Paymob) delegate to this orchestrator
/// after verifying their signatures, ensuring identical subscription lifecycle
/// management regardless of which gateway triggered the event.
///
/// Architecture contract:
///  - Flow A = Tenant pays Platform for an Edition subscription
///  - Flow B = End-User pays Tenant for a TenantPlan subscription (triggers commission recording)
/// </summary>
public interface IWebhookOrchestrator
{
    // ── Flow A: Tenant ↔ Platform ──────────────────────────────────────────────

    /// <summary>
    /// Activate a TenantSubscription that was pending payment.
    /// Creates an Invoice, records a PaymentTransaction, invalidates FeatureCache,
    /// and dispatches SubscriptionActivatedEvent.
    /// </summary>
    Task<Result> ActivateTenantSubscriptionAsync(
        Guid subscriptionId,
        PaymentGatewayType gateway,
        string gatewayCustomerId,
        string gatewaySubscriptionId,
        decimal amount,
        Currency currency,
        string gatewayTransactionId,
        CancellationToken ct
    );

    /// <summary>
    /// Record a successful recurring payment against an active TenantSubscription.
    /// Creates Invoice + PaymentTransaction. Does NOT change subscription status.
    /// </summary>
    Task<Result> RecordTenantRecurringPaymentAsync(
        string gatewaySubscriptionId,
        PaymentGatewayType gateway,
        string gatewayTransactionId,
        decimal amount,
        Currency currency,
        CancellationToken ct
    );

    /// <summary>
    /// Records a failed tenant payment attempt without treating it as a refund.
    /// The subscription reference may be either the internal subscription ID or
    /// the gateway subscription/order ID.
    /// </summary>
    Task<Result> RecordTenantPaymentFailureAsync(
        string subscriptionReference,
        PaymentGatewayType gateway,
        string gatewayTransactionId,
        decimal amount,
        Currency currency,
        string failureReason,
        CancellationToken ct
    );

    /// <summary>
    /// Cancel a TenantSubscription by gateway subscription ID.
    /// Sets Status=Canceled, IsActive=false, dispatches event, invalidates cache.
    /// </summary>
    Task<Result> CancelTenantSubscriptionAsync(string gatewaySubscriptionId, CancellationToken ct);

    /// <summary>
    /// Move a TenantSubscription to PastDue / grace period.
    /// Used when a recurring payment fails (BILLING.SUBSCRIPTION.SUSPENDED, invoice.payment_failed, etc.)
    /// </summary>
    Task<Result> SuspendTenantSubscriptionAsync(
        string gatewaySubscriptionId,
        int graceDays,
        CancellationToken ct
    );

    /// <summary>
    /// Record a refund transaction against a TenantSubscription.
    /// Updates the matching PaymentTransaction status; optionally credits Invoice.
    /// </summary>
    Task<Result> RecordTenantRefundAsync(
        string gatewayTransactionId,
        decimal refundAmount,
        PaymentGatewayType gateway,
        CancellationToken ct
    );

    /// <summary>
    /// Record a gateway refund using its own identifier and the original payment identifier.
    /// </summary>
    Task<Result> RecordTenantRefundAsync(
        string originalGatewayTransactionId,
        string refundGatewayTransactionId,
        decimal refundAmount,
        Currency? refundCurrency,
        PaymentGatewayType gateway,
        CancellationToken ct
    );

    // ── Flow B: User ↔ Tenant (via Platform commission) ───────────────────────

    /// <summary>
    /// Activate a CustomerAccountSubscription (Tier 2) after a successful payment.
    /// Sets status=Active, calculates ExpiresAt from billingCycle,
    /// dispatches CustomerAccountSubscriptionActivatedByPaymentEvent,
    /// AND records a CommissionLedgerEntry for the platform commission.
    /// </summary>
    Task<Result> ActivateCustomerAccountSubscriptionAsync(
        Guid customerAccountSubscriptionId,
        PaymentGatewayType gateway,
        string gatewayTransactionId,
        decimal grossAmount,
        Currency currency,
        string billingCycle,
        CancellationToken ct
    );

    /// <summary>
    /// Record a commission ledger entry for a completed user-to-tenant payment.
    /// Called for PayPal/Paymob flows where money goes directly to tenant
    /// and platform collects commission via monthly post-billing invoicing.
    /// NOT called for Stripe Connect — that uses application_fee_amount.
    /// </summary>
    Task RecordPostBillingCommissionAsync(
        Guid tenantId,
        Guid customerAccountSubscriptionId,
        PaymentGatewayType gateway,
        string gatewayTransactionId,
        decimal grossAmount,
        Currency currency,
        CancellationToken ct
    );

    // ── Idempotency helper ─────────────────────────────────────────────────────

    /// <summary>
    /// Returns true if the gateway transaction ID has already been processed.
    /// Prevents duplicate processing when gateways retry webhook delivery.
    /// </summary>
    Task<bool> IsTransactionAlreadyProcessedAsync(
        string gatewayTransactionId,
        CancellationToken ct
    );
}
