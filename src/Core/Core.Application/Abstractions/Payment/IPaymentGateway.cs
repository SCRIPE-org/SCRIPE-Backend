namespace Core.Application.Abstractions.Payment;

/// <summary>
/// Abstraction for payment gateway operations.
/// Implementations: StripePaymentGateway, (future) PayPalPaymentGateway, PaymobPaymentGateway.
///
/// Design: Single interface with all operations. If a provider doesn't support
/// a specific operation (e.g., PayPal doesn't have Customer Portal),
/// it should throw NotSupportedException with a clear message.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>
    /// Creates a hosted checkout session for self-service subscriptions.
    /// The returned URL should be used to redirect the tenant to the payment page.
    /// </summary>
    /// <param name="request">Checkout configuration with edition, pricing, and customer details.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Session ID and redirect URL.</returns>
    Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        CheckoutRequest request,
        CancellationToken ct = default
    );

    /// <summary>
    /// Creates a reusable payment link for Contact Sales / admin-generated flows.
    /// Admin sends this link to the client; payment is processed when they complete it.
    /// </summary>
    /// <param name="request">Payment link configuration.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Shareable payment link URL.</returns>
    Task<PaymentLinkResult> CreatePaymentLinkAsync(
        PaymentLinkRequest request,
        CancellationToken ct = default
    );

    /// <summary>
    /// Creates a customer billing portal session for self-service management.
    /// Allows customers to update payment methods, view invoices, upgrade/downgrade, and cancel.
    /// </summary>
    /// <param name="gatewayCustomerId">The gateway's customer identifier (e.g., Stripe cus_xxx).</param>
    /// <param name="returnUrl">URL to redirect to when the customer exits the portal.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Portal session URL.</returns>
    Task<PortalSessionResult> CreatePortalSessionAsync(
        string gatewayCustomerId,
        string returnUrl,
        CancellationToken ct = default
    );

    /// <summary>
    /// Cancels a subscription in the payment gateway.
    /// </summary>
    /// <param name="gatewaySubscriptionId">The gateway's subscription identifier.</param>
    /// <param name="immediately">If true, cancel immediately. If false, cancel at end of billing period.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True if cancellation was successful.</returns>
    Task<bool> CancelSubscriptionAsync(
        string gatewaySubscriptionId,
        bool immediately = false,
        CancellationToken ct = default
    );

    /// <summary>
    /// Verifies an incoming webhook payload using the gateway's signing secret (HMAC).
    /// This is the primary security mechanism — never process unverified webhooks.
    /// </summary>
    /// <param name="payload">Raw request body.</param>
    /// <param name="signatureHeader">The signature header value (e.g., Stripe-Signature).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Verification result with event type and metadata.</returns>
    Task<WebhookVerificationResult> VerifyWebhookAsync(
        string payload,
        string signatureHeader,
        CancellationToken ct = default
    );

    /// <summary>
    /// Creates a customer record in the payment gateway.
    /// Should be called during tenant onboarding to establish a billing identity.
    /// </summary>
    /// <param name="email">Customer email address.</param>
    /// <param name="name">Customer display name.</param>
    /// <param name="metadata">Optional metadata (e.g., tenantId, editionId).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The gateway's customer identifier.</returns>
    Task<CreateCustomerResult> CreateCustomerAsync(
        string email,
        string name,
        Dictionary<string, string>? metadata = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Reads back a hosted checkout session's current state from the gateway.
    /// Used by the signup reconciliation sweep (webhook-outage recovery) and resume flows.
    /// Default: not supported by this gateway.
    /// </summary>
    Task<GatewayCheckoutSessionInfo?> GetCheckoutSessionAsync(
        string sessionId,
        CancellationToken ct = default
    ) =>
        throw new NotSupportedException(
            $"{GatewayName} does not support checkout session read-back."
        );

    /// <summary>
    /// Reads back a gateway subscription's current state (status, trial end).
    /// Default: not supported by this gateway.
    /// </summary>
    Task<GatewaySubscriptionInfo?> GetSubscriptionAsync(
        string gatewaySubscriptionId,
        CancellationToken ct = default
    ) => throw new NotSupportedException($"{GatewayName} does not support subscription read-back.");

    /// <summary>
    /// Expires an open hosted checkout session so it can no longer be completed.
    /// Used when a pending signup is abandoned, resumed with a fresh session, or changes plan (R3).
    /// Default: not supported by this gateway.
    /// </summary>
    Task<bool> ExpireCheckoutSessionAsync(string sessionId, CancellationToken ct = default) =>
        throw new NotSupportedException($"{GatewayName} does not support checkout session expiry.");

    /// <summary>
    /// The name of this payment gateway (e.g., "Stripe", "PayPal", "Paymob").
    /// Used for logging and PaymentTransaction.Gateway field.
    /// </summary>
    string GatewayName { get; }

    /// <summary>
    /// Verifies that the gateway connection is correctly configured.
    /// Used when a tenant inputs custom gateway credentials to ensure they are valid.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>True if the connection is successful and credentials are valid.</returns>
    Task<bool> VerifyConnectionAsync(CancellationToken ct = default);
}
