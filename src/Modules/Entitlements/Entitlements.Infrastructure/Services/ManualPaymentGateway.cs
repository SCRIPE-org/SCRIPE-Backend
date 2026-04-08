using Core.Application.Abstractions.Payment;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Manual/offline payment gateway — no external provider integration.
/// 
/// Used when:
/// - The platform operates on manual billing (invoices sent offline)
/// - Testing without Stripe/PayPal credentials
/// - Self-hosted deployments without payment processing
///
/// All operations return stub results. Subscriptions and billing
/// are managed manually by platform administrators.
/// </summary>
public class ManualPaymentGateway : IPaymentGateway
{
    private readonly ILogger<ManualPaymentGateway> _logger;

    public ManualPaymentGateway(ILogger<ManualPaymentGateway> logger)
    {
        _logger = logger;
    }

    public Task<string> CreateCustomerAsync(Guid tenantId, string email, string name,
        Dictionary<string, string>? metadata = null, CancellationToken ct = default)
    {
        var id = $"manual_cus_{tenantId:N}";
        _logger.LogInformation("Manual gateway: Created customer {CustomerId} for tenant {TenantId}", id, tenantId);
        return Task.FromResult(id);
    }

    public Task UpdateCustomerAsync(string customerId, string email, string name, CancellationToken ct = default)
    {
        _logger.LogInformation("Manual gateway: Updated customer {CustomerId}", customerId);
        return Task.CompletedTask;
    }

    public Task<CheckoutSessionResult> CreateCheckoutSessionAsync(CreateCheckoutRequest request, CancellationToken ct = default)
    {
        // Manual billing: return a link to the admin contact page
        _logger.LogWarning("Manual gateway: Checkout requested for tenant {TenantId} — contact admin for billing",
            request.TenantId);
        return Task.FromResult(new CheckoutSessionResult(
            $"manual_session_{Guid.NewGuid():N}",
            request.SuccessUrl ?? "/billing/contact-admin"));
    }

    public Task<BillingPortalResult> CreateBillingPortalSessionAsync(string customerId, string returnUrl, CancellationToken ct = default)
    {
        return Task.FromResult(new BillingPortalResult(returnUrl));
    }

    public Task<PaymentSubscriptionResult> GetSubscriptionAsync(string subscriptionId, CancellationToken ct = default)
    {
        return Task.FromResult(new PaymentSubscriptionResult(
            subscriptionId, "active", DateTime.UtcNow, DateTime.UtcNow.AddYears(100),
            null, null, false, new Dictionary<string, string>()));
    }

    public Task CancelSubscriptionAsync(string subscriptionId, bool immediately, CancellationToken ct = default)
    {
        _logger.LogInformation("Manual gateway: Subscription {Id} canceled", subscriptionId);
        return Task.CompletedTask;
    }

    public Task<PaymentSubscriptionResult> UpdateSubscriptionAsync(string subscriptionId, string newPriceId,
        bool prorate = true, CancellationToken ct = default)
    {
        return Task.FromResult(new PaymentSubscriptionResult(
            subscriptionId, "active", DateTime.UtcNow, DateTime.UtcNow.AddMonths(1),
            null, null, false, new Dictionary<string, string>()));
    }

    public Task<RefundResult> CreateRefundAsync(string paymentIntentId, decimal? amount = null,
        string? reason = null, CancellationToken ct = default)
    {
        _logger.LogInformation("Manual gateway: Refund requested for {PaymentIntentId}", paymentIntentId);
        return Task.FromResult(new RefundResult($"manual_refund_{Guid.NewGuid():N}", "succeeded", amount ?? 0, "usd"));
    }

    public Task<WebhookEventResult> ConstructWebhookEventAsync(string payload, string signature, CancellationToken ct = default)
    {
        return Task.FromResult(new WebhookEventResult("manual.event", Guid.NewGuid().ToString(), "Manual", payload));
    }

    public Task<PaymentInvoiceResult> GetInvoiceAsync(string invoiceId, CancellationToken ct = default)
    {
        return Task.FromResult(new PaymentInvoiceResult(
            invoiceId, "MANUAL-001", "paid", 0, 0, 0, "usd", null, null,
            DateTime.UtcNow, null, null));
    }

    public Task<IReadOnlyList<PaymentInvoiceResult>> ListInvoicesAsync(string customerId, int limit = 10, CancellationToken ct = default)
    {
        return Task.FromResult<IReadOnlyList<PaymentInvoiceResult>>(Array.Empty<PaymentInvoiceResult>());
    }

    public Task<string> SyncProductAsync(Guid editionId, string name, string description, CancellationToken ct = default)
    {
        return Task.FromResult($"manual_prod_{editionId:N}");
    }

    public Task<string> SyncPriceAsync(string productId, decimal amount, string currency, string interval, CancellationToken ct = default)
    {
        return Task.FromResult($"manual_price_{productId}_{amount}_{currency}");
    }
}
