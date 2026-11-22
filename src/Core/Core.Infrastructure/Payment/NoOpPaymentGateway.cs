using Core.Application.Abstractions.Payment;

namespace Core.Infrastructure.Payment;

/// <summary>
/// No-op payment gateway — all operations throw NotSupportedException.
/// Used when the Entitlements module is not deployed or Stripe is not configured.
/// The Entitlements module overrides this with the real StripePaymentGateway.
/// </summary>
public class NoOpPaymentGateway : IPaymentGateway
{
    public string GatewayName => "NoOp";

    public Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CheckoutRequest request,
        CancellationToken ct = default
    ) =>
        throw new NotSupportedException(
            "Payment gateway is not configured. Enable the Entitlements module and configure Stripe settings."
        );

    public Task<PaymentLinkResult> CreatePaymentLinkAsync(
        PaymentLinkRequest request,
        CancellationToken ct = default
    ) =>
        throw new NotSupportedException(
            "Payment gateway is not configured. Enable the Entitlements module and configure Stripe settings."
        );

    public Task<PortalSessionResult> CreatePortalSessionAsync(
        string gatewayCustomerId,
        string returnUrl,
        CancellationToken ct = default
    ) =>
        throw new NotSupportedException(
            "Payment gateway is not configured. Enable the Entitlements module and configure Stripe settings."
        );

    public Task<bool> CancelSubscriptionAsync(
        string gatewaySubscriptionId,
        bool immediately = false,
        CancellationToken ct = default
    ) =>
        throw new NotSupportedException(
            "Payment gateway is not configured. Enable the Entitlements module and configure Stripe settings."
        );

    public Task<WebhookVerificationResult> VerifyWebhookAsync(
        string payload,
        string signatureHeader,
        CancellationToken ct = default
    ) =>
        Task.FromResult(
            new WebhookVerificationResult
            {
                IsValid = false,
                EventType = string.Empty,
                EventId = string.Empty,
                RawJson = payload,
            }
        );

    public Task<CreateCustomerResult> CreateCustomerAsync(
        string email,
        string name,
        Dictionary<string, string>? metadata = null,
        CancellationToken ct = default
    ) =>
        throw new NotSupportedException(
            "Payment gateway is not configured. Enable the Entitlements module and configure Stripe settings."
        );

    public Task<bool> VerifyConnectionAsync(CancellationToken ct = default) =>
        throw new NotSupportedException(
            "Payment gateway is not configured. Enable the Entitlements module and configure Stripe settings."
        );
}
