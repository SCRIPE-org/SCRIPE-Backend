namespace Entitlements.Application.DTOs;

/// <summary>Response for creating a Stripe Checkout Session.</summary>
public record CheckoutSessionResponse(string SessionId, string Url);

/// <summary>Response for creating a Stripe Billing Portal session.</summary>
public record BillingPortalResponse(string Url);

/// <summary>Request DTO for creating a checkout session (bound from controller body).</summary>
public record CreateCheckoutRequest(
    string EditionId,
    string SubscriptionType,
    string? Currency,
    string? PromoCode,
    string SuccessUrl,
    string CancelUrl
);

/// <summary>Request DTO for creating a billing portal session.</summary>
public record CreateBillingPortalRequest(string ReturnUrl);

/// <summary>Request DTO for canceling a Stripe subscription.</summary>
public record CancelStripeSubscriptionRequest(bool Immediately = false);

/// <summary>Response for creating a reusable payment link (Contact Sales flow).</summary>
public record PaymentLinkResponse(string Url, string LinkId);

/// <summary>Request DTO for creating a payment link (bound from controller body).</summary>
public record CreatePaymentLinkRequest(
    string EditionId,
    string SubscriptionType,
    string? Currency
);
