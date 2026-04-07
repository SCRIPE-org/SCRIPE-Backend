namespace Core.Application.Abstractions.Payment;

/// <summary>
/// Payment gateway abstraction enabling swappable providers (Stripe, PayPal, Manual).
/// Handles Tier 1 billing: Platform → Tenant subscription payments.
///
/// Default implementation uses Stripe. Future providers can implement this interface
/// and be registered in DI based on configuration.
///
/// NOTE: This is for PLATFORM-level billing (editions, tenant subscriptions).
/// For tenant→user billing via Stripe Connect, see <see cref="IConnectedAccountService"/>.
/// </summary>
public interface IPaymentGateway
{
    // ── Customer Management ──

    /// <summary>
    /// Creates a customer in the payment provider (e.g., Stripe Customer).
    /// Returns the provider's customer ID.
    /// </summary>
    Task<string> CreateCustomerAsync(
        Guid tenantId,
        string email,
        string name,
        Dictionary<string, string>? metadata = null,
        CancellationToken ct = default);

    /// <summary>
    /// Updates an existing customer's details in the payment provider.
    /// </summary>
    Task UpdateCustomerAsync(
        string customerId,
        string email,
        string name,
        CancellationToken ct = default);

    // ── Checkout Sessions ──

    /// <summary>
    /// Creates a hosted checkout session (e.g., Stripe Checkout).
    /// Returns a session ID and URL to redirect the tenant to.
    /// PCI-compliant: card data never touches NEXORA servers.
    /// </summary>
    Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CreateCheckoutRequest request,
        CancellationToken ct = default);

    /// <summary>
    /// Creates a billing portal session for self-service subscription management.
    /// Tenant can update payment methods, view invoices, cancel subscription.
    /// </summary>
    Task<BillingPortalResult> CreateBillingPortalSessionAsync(
        string customerId,
        string returnUrl,
        CancellationToken ct = default);

    // ── Subscriptions ──

    /// <summary>
    /// Retrieves current subscription status from the payment provider.
    /// Used for reconciliation and status verification.
    /// </summary>
    Task<PaymentSubscriptionResult> GetSubscriptionAsync(
        string subscriptionId,
        CancellationToken ct = default);

    /// <summary>
    /// Cancels a subscription. If <paramref name="immediately"/> is false,
    /// the subscription remains active until the current billing period ends.
    /// </summary>
    Task CancelSubscriptionAsync(
        string subscriptionId,
        bool immediately,
        CancellationToken ct = default);

    /// <summary>
    /// Updates a subscription to a new price (upgrade/downgrade).
    /// Stripe handles proration automatically.
    /// </summary>
    Task<PaymentSubscriptionResult> UpdateSubscriptionAsync(
        string subscriptionId,
        string newPriceId,
        bool prorate = true,
        CancellationToken ct = default);

    // ── Refunds ──

    /// <summary>
    /// Issues a full or partial refund for a payment.
    /// </summary>
    Task<RefundResult> CreateRefundAsync(
        string paymentIntentId,
        decimal? amount = null,
        string? reason = null,
        CancellationToken ct = default);

    // ── Webhooks ──

    /// <summary>
    /// Verifies and constructs a webhook event from the raw payload and signature.
    /// Throws if signature verification fails.
    /// </summary>
    Task<WebhookEventResult> ConstructWebhookEventAsync(
        string payload,
        string signature,
        CancellationToken ct = default);

    // ── Invoices ──

    /// <summary>
    /// Retrieves a specific invoice from the payment provider.
    /// </summary>
    Task<PaymentInvoiceResult> GetInvoiceAsync(
        string invoiceId,
        CancellationToken ct = default);

    /// <summary>
    /// Lists recent invoices for a customer.
    /// </summary>
    Task<IReadOnlyList<PaymentInvoiceResult>> ListInvoicesAsync(
        string customerId,
        int limit = 10,
        CancellationToken ct = default);

    // ── Product & Price Sync ──

    /// <summary>
    /// Ensures a product exists in the payment provider matching the NEXORA edition.
    /// Creates if not exists, updates if changed. Returns the provider's product ID.
    /// </summary>
    Task<string> SyncProductAsync(
        Guid editionId,
        string name,
        string description,
        CancellationToken ct = default);

    /// <summary>
    /// Ensures a price exists in the payment provider matching the NEXORA edition price.
    /// Returns the provider's price ID.
    /// </summary>
    Task<string> SyncPriceAsync(
        string productId,
        decimal amount,
        string currency,
        string interval,
        CancellationToken ct = default);
}
