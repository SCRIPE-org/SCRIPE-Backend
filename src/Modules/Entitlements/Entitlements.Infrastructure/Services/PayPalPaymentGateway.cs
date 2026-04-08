using Core.Application.Abstractions.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// PayPal payment gateway implementation (stub — ready for integration).
///
/// Implements <see cref="IPaymentGateway"/> for PayPal REST API v2.
/// When activated, set appsettings.json:
///   "Payment:Provider" = "PayPal"
///   "Payment:PayPal:ClientId" = "..."
///   "Payment:PayPal:ClientSecret" = "..."
///
/// TODO: Install PayPalCheckoutSdk NuGet package and implement full API calls.
/// Each method has comments showing the PayPal API endpoint to call.
/// </summary>
public class PayPalPaymentGateway : IPaymentGateway
{
    private readonly PayPalProviderSettings _settings;
    private readonly ILogger<PayPalPaymentGateway> _logger;

    public PayPalPaymentGateway(
        IOptions<PaymentSettings> settings,
        ILogger<PayPalPaymentGateway> logger)
    {
        _settings = settings.Value.PayPal;
        _logger = logger;
    }

    public Task<string> CreateCustomerAsync(Guid tenantId, string email, string name,
        Dictionary<string, string>? metadata = null, CancellationToken ct = default)
    {
        // PayPal doesn't have a "Customer" concept like Stripe.
        // Use the tenant email as the customer identifier.
        var id = $"paypal_cus_{tenantId:N}";
        _logger.LogInformation("PayPal: Mapped customer {Id} for tenant {TenantId}", id, tenantId);
        return Task.FromResult(id);
    }

    public Task UpdateCustomerAsync(string customerId, string email, string name, CancellationToken ct = default)
    {
        // PayPal: No direct customer update API. Customer info comes from PayPal account.
        _logger.LogDebug("PayPal: Customer update is a no-op (managed by PayPal account)");
        return Task.CompletedTask;
    }

    public Task<CheckoutSessionResult> CreateCheckoutSessionAsync(CreateCheckoutRequest request, CancellationToken ct = default)
    {
        // TODO: POST /v2/checkout/orders
        // API: https://developer.paypal.com/docs/api/orders/v2/#orders_create
        // Creates an order with payment capture intent, returns approval URL.
        throw new NotImplementedException(
            "PayPal checkout not yet implemented. Install PayPalCheckoutSdk and implement POST /v2/checkout/orders. " +
            "See: https://developer.paypal.com/docs/api/orders/v2/");
    }

    public Task<BillingPortalResult> CreateBillingPortalSessionAsync(string customerId, string returnUrl, CancellationToken ct = default)
    {
        // PayPal: No equivalent to Stripe Billing Portal.
        // Redirect to PayPal's subscription management page.
        var url = _settings.UseSandbox
            ? "https://www.sandbox.paypal.com/myaccount/autopay/"
            : "https://www.paypal.com/myaccount/autopay/";
        return Task.FromResult(new BillingPortalResult(url));
    }

    public Task<PaymentSubscriptionResult> GetSubscriptionAsync(string subscriptionId, CancellationToken ct = default)
    {
        // TODO: GET /v1/billing/subscriptions/{id}
        // API: https://developer.paypal.com/docs/api/subscriptions/v1/#subscriptions_get
        throw new NotImplementedException(
            "PayPal subscription retrieval not yet implemented. " +
            "See: https://developer.paypal.com/docs/api/subscriptions/v1/");
    }

    public Task CancelSubscriptionAsync(string subscriptionId, bool immediately, CancellationToken ct = default)
    {
        // TODO: POST /v1/billing/subscriptions/{id}/cancel
        throw new NotImplementedException("PayPal subscription cancellation not yet implemented.");
    }

    public Task<PaymentSubscriptionResult> UpdateSubscriptionAsync(string subscriptionId, string newPriceId,
        bool prorate = true, CancellationToken ct = default)
    {
        // TODO: POST /v1/billing/subscriptions/{id}/revise
        throw new NotImplementedException("PayPal subscription update not yet implemented.");
    }

    public Task<RefundResult> CreateRefundAsync(string paymentIntentId, decimal? amount = null,
        string? reason = null, CancellationToken ct = default)
    {
        // TODO: POST /v2/payments/captures/{capture_id}/refund
        throw new NotImplementedException("PayPal refund not yet implemented.");
    }

    public Task<WebhookEventResult> ConstructWebhookEventAsync(string payload, string signature, CancellationToken ct = default)
    {
        // TODO: POST /v1/notifications/verify-webhook-signature
        // MUST use PayPal's API to verify (not HMAC like Stripe).
        // API: https://developer.paypal.com/docs/api/webhooks/v1/#verify-webhook-signature_post
        throw new NotImplementedException(
            "PayPal webhook verification not yet implemented. " +
            "See: https://developer.paypal.com/docs/api/webhooks/v1/");
    }

    public Task<PaymentInvoiceResult> GetInvoiceAsync(string invoiceId, CancellationToken ct = default)
    {
        // TODO: GET /v2/invoicing/invoices/{invoice_id}
        throw new NotImplementedException("PayPal invoice retrieval not yet implemented.");
    }

    public Task<IReadOnlyList<PaymentInvoiceResult>> ListInvoicesAsync(string customerId, int limit = 10, CancellationToken ct = default)
    {
        // TODO: POST /v2/invoicing/invoices?page={page_number}&page_size={limit}
        throw new NotImplementedException("PayPal invoice listing not yet implemented.");
    }

    public Task<string> SyncProductAsync(Guid editionId, string name, string description, CancellationToken ct = default)
    {
        // TODO: POST /v1/catalogs/products
        throw new NotImplementedException("PayPal product sync not yet implemented.");
    }

    public Task<string> SyncPriceAsync(string productId, decimal amount, string currency, string interval, CancellationToken ct = default)
    {
        // TODO: POST /v1/billing/plans
        throw new NotImplementedException("PayPal price/plan sync not yet implemented.");
    }
}
