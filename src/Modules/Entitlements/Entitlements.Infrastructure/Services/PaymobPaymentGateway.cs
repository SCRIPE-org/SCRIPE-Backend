using Core.Application.Abstractions.Payment;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Paymob payment gateway implementation (stub — popular in MENA region).
///
/// Implements <see cref="IPaymentGateway"/> for Paymob Accept API.
/// When activated, set appsettings.json:
///   "Payment:Provider" = "Paymob"
///   "Payment:Paymob:ApiKey" = "..."
///   "Payment:Paymob:CardIntegrationId" = "..."
///   "Payment:Paymob:HmacSecret" = "..."
///
/// TODO: Install Paymob SDK or use HttpClient for REST API.
/// Docs: https://docs.paymob.com/docs/accept-standard-redirect
/// </summary>
public class PaymobPaymentGateway : IPaymentGateway
{
    private readonly PaymobProviderSettings _settings;
    private readonly ILogger<PaymobPaymentGateway> _logger;

    public PaymobPaymentGateway(
        IOptions<PaymentSettings> settings,
        ILogger<PaymobPaymentGateway> logger)
    {
        _settings = settings.Value.Paymob;
        _logger = logger;
    }

    public Task<string> CreateCustomerAsync(Guid tenantId, string email, string name,
        Dictionary<string, string>? metadata = null, CancellationToken ct = default)
    {
        // Paymob doesn't have a standalone Customer API.
        // Customer data is embedded in each payment/order.
        var id = $"paymob_cus_{tenantId:N}";
        _logger.LogInformation("Paymob: Created customer reference {Id} for tenant {TenantId}", id, tenantId);
        return Task.FromResult(id);
    }

    public Task UpdateCustomerAsync(string customerId, string email, string name, CancellationToken ct = default)
    {
        _logger.LogDebug("Paymob: Customer update is a no-op (embedded in orders)");
        return Task.CompletedTask;
    }

    public Task<CheckoutSessionResult> CreateCheckoutSessionAsync(CreateCheckoutRequest request, CancellationToken ct = default)
    {
        // Paymob Accept flow:
        // 1. POST /api/auth/tokens → get auth token
        // 2. POST /api/ecommerce/orders → create order
        // 3. POST /api/acceptance/payment_keys → get payment key
        // 4. Redirect to iframe: https://accept.paymob.com/api/acceptance/iframes/{iframe_id}?payment_token={key}
        //
        // Docs: https://docs.paymob.com/docs/accept-standard-redirect
        throw new NotImplementedException(
            "Paymob checkout not yet implemented. " +
            "See: https://docs.paymob.com/docs/accept-standard-redirect");
    }

    public Task<BillingPortalResult> CreateBillingPortalSessionAsync(string customerId, string returnUrl, CancellationToken ct = default)
    {
        // Paymob has no self-service billing portal.
        // Return the app's settings page.
        return Task.FromResult(new BillingPortalResult(returnUrl));
    }

    public Task<PaymentSubscriptionResult> GetSubscriptionAsync(string subscriptionId, CancellationToken ct = default)
    {
        // Paymob supports recurring payments via tokenized cards.
        // GET /api/acceptance/subscriptions/{id}
        throw new NotImplementedException("Paymob subscription retrieval not yet implemented.");
    }

    public Task CancelSubscriptionAsync(string subscriptionId, bool immediately, CancellationToken ct = default)
    {
        throw new NotImplementedException("Paymob subscription cancellation not yet implemented.");
    }

    public Task<PaymentSubscriptionResult> UpdateSubscriptionAsync(string subscriptionId, string newPriceId,
        bool prorate = true, CancellationToken ct = default)
    {
        throw new NotImplementedException("Paymob subscription update not yet implemented.");
    }

    public Task<RefundResult> CreateRefundAsync(string paymentIntentId, decimal? amount = null,
        string? reason = null, CancellationToken ct = default)
    {
        // POST /api/acceptance/void_refund/refund
        // Docs: https://docs.paymob.com/docs/refund
        throw new NotImplementedException("Paymob refund not yet implemented.");
    }

    public Task<WebhookEventResult> ConstructWebhookEventAsync(string payload, string signature, CancellationToken ct = default)
    {
        // Paymob uses HMAC-SHA512 for webhook verification.
        // Concatenate specific fields in order → HMAC with HmacSecret → compare.
        // Docs: https://docs.paymob.com/docs/transaction-callbacks
        throw new NotImplementedException(
            "Paymob webhook verification not yet implemented. " +
            "See: https://docs.paymob.com/docs/transaction-callbacks");
    }

    public Task<PaymentInvoiceResult> GetInvoiceAsync(string invoiceId, CancellationToken ct = default)
    {
        // Paymob: GET /api/acceptance/transactions/{id}
        throw new NotImplementedException("Paymob invoice retrieval not yet implemented.");
    }

    public Task<IReadOnlyList<PaymentInvoiceResult>> ListInvoicesAsync(string customerId, int limit = 10, CancellationToken ct = default)
    {
        throw new NotImplementedException("Paymob invoice listing not yet implemented.");
    }

    public Task<string> SyncProductAsync(Guid editionId, string name, string description, CancellationToken ct = default)
    {
        // Paymob doesn't have a Product catalog. Plans are managed internally.
        return Task.FromResult($"paymob_prod_{editionId:N}");
    }

    public Task<string> SyncPriceAsync(string productId, decimal amount, string currency, string interval, CancellationToken ct = default)
    {
        return Task.FromResult($"paymob_price_{productId}_{amount}_{currency}");
    }
}
