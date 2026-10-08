

namespace Entitlements.Application.DTOs;

/// <summary>Response for creating a Stripe Checkout Session.</summary>
/// <summary>
/// Represents the CheckoutSessionResponse type.
/// </summary>
public record CheckoutSessionResponse(
    string SessionId,
    string Url,
    /// <summary>Base64 data URI of the QR code (null if not requested).</summary>
    string? QrCodeBase64 = null,
    /// <summary>True if a payment link email was sent to the tenant admin.</summary>
    bool EmailSent = false,
    /// <summary>UTC timestamp when the checkout session expires (L-12).</summary>
    DateTime? ExpiresAt = null
);

/// <summary>Response for creating a Stripe Billing Portal session.</summary>
/// <summary>
/// Represents the BillingPortalResponse type.
/// </summary>
public record BillingPortalResponse(string Url);

/// <summary>Request DTO for creating a checkout session (bound from controller body).</summary>
/// <summary>
/// Represents the CreateCheckoutRequest type.
/// </summary>
public record CreateCheckoutRequest(
    string EditionId,
    string SubscriptionType,
    string? Currency,
    string? PromoCode,
    string SuccessUrl,
    string CancelUrl,
    /// <summary>When true, generates a QR code for the checkout URL.</summary>
    bool GenerateQrCode = false,
    /// <summary>When set, sends the payment link to this email address.</summary>
    string? SendToEmail = null,
    /// <summary>Tenant name for the email template.</summary>
    string? TenantName = null,
    /// <summary>Explicitly select a gateway (Stripe, PayPal, Paymob), overriding tenant/global defaults.</summary>
    string? GatewayOverride = null
);

/// <summary>Request DTO for creating a billing portal session.</summary>
/// <summary>
/// Represents the CreateBillingPortalRequest type.
/// </summary>
public record CreateBillingPortalRequest(string ReturnUrl);

/// <summary>Request DTO for canceling a gateway subscription (Stripe, PayPal, Paymob).</summary>
/// <summary>
/// Represents the CancelGatewaySubscriptionRequest type.
/// </summary>
public record CancelGatewaySubscriptionRequest(bool Immediately = false);

/// <summary>Backward-compatible alias.</summary>
[Obsolete("Use CancelGatewaySubscriptionRequest instead")]
/// <summary>
/// Represents the CancelStripeSubscriptionRequest type.
/// </summary>
public record CancelStripeSubscriptionRequest(bool Immediately = false);

/// <summary>Response for creating a reusable payment link (Contact Sales flow).</summary>
/// <summary>
/// Represents the PaymentLinkResponse type.
/// </summary>
public record PaymentLinkResponse(string Url, string LinkId);

/// <summary>Request DTO for creating a payment link (bound from controller body).</summary>
/// <summary>
/// Represents the CreatePaymentLinkRequest type.
/// </summary>
public record CreatePaymentLinkRequest(
    string EditionId,
    string SubscriptionType,
    string? Currency
);
