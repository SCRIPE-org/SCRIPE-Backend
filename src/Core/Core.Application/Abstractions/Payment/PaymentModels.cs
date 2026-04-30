namespace Core.Application.Abstractions.Payment;

// ═══════════════════════════════════════════════════════════════════
// Gateway-Agnostic Payment Models
// These DTOs are used by IPaymentGateway — no Stripe/PayPal types here.
// ═══════════════════════════════════════════════════════════════════

#region Checkout Session (Self-Service Subscriptions)

/// <summary>
/// Request to create a hosted checkout session for self-service subscription.
/// </summary>
public record CheckoutRequest
{
    /// <summary>Internal tenant ID for correlation.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Internal edition ID being subscribed to.</summary>
    public Guid EditionId { get; init; }

    /// <summary>Internal subscription ID (created before checkout, status=PendingPayment).</summary>
    public Guid SubscriptionId { get; init; }

    /// <summary>
    /// Internal EditionPrice ID for GatewayPriceMapping cache lookups.
    /// If provided (non-empty), the PayPal gateway will check the cache before
    /// creating new Products and Plans in the gateway API.
    /// </summary>
    public Guid EditionPriceId { get; init; } = Guid.Empty;

    /// <summary>Display name of the edition (e.g., "Professional").</summary>
    public string EditionName { get; init; } = string.Empty;

    /// <summary>Amount in the smallest currency unit (e.g., cents for USD).</summary>
    public long AmountInSmallestUnit { get; init; }

    /// <summary>ISO 4217 currency code (e.g., "usd", "eur", "egp").</summary>
    public string Currency { get; init; } = "usd";

    /// <summary>Billing interval: "month", "year".</summary>
    public string BillingInterval { get; init; } = "month";

    /// <summary>Customer email address.</summary>
    public string? CustomerEmail { get; init; }

    /// <summary>Customer display name.</summary>
    public string CustomerName { get; init; } = string.Empty;

    /// <summary>Existing gateway customer ID if available (e.g., Stripe cus_xxx).</summary>
    public string? GatewayCustomerId { get; init; }

    /// <summary>Optional promotion/coupon code to apply.</summary>
    public string? PromotionCode { get; init; }

    /// <summary>URL to redirect to on successful payment.</summary>
    public string SuccessUrl { get; init; } = string.Empty;

    /// <summary>URL to redirect to if user cancels checkout.</summary>
    public string CancelUrl { get; init; } = string.Empty;

    /// <summary>Arbitrary key-value metadata to attach to the checkout session.</summary>
    public Dictionary<string, string> Metadata { get; init; } = new();
}

/// <summary>
/// Result of creating a checkout session.
/// </summary>
public record CheckoutSessionResult
{
    /// <summary>Gateway session identifier.</summary>
    public string SessionId { get; init; } = string.Empty;

    /// <summary>URL to redirect the user to for payment.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>Gateway customer ID (may be newly created).</summary>
    public string? GatewayCustomerId { get; init; }

    /// <summary>UTC timestamp when the checkout session expires (L-12).</summary>
    public DateTime? ExpiresAt { get; init; }
}

#endregion

#region Payment Link (Contact Sales / Admin-Generated)

/// <summary>
/// Request to create a reusable payment link for admin-assisted sales.
/// </summary>
public record PaymentLinkRequest
{
    /// <summary>Internal subscription ID for correlation.</summary>
    public Guid SubscriptionId { get; init; }

    /// <summary>Display name shown on the payment page.</summary>
    public string EditionName { get; init; } = string.Empty;

    /// <summary>Amount in the smallest currency unit.</summary>
    public long AmountInSmallestUnit { get; init; }

    /// <summary>ISO 4217 currency code.</summary>
    public string Currency { get; init; } = "usd";

    /// <summary>Billing interval: "month", "year", "one_time".</summary>
    public string BillingInterval { get; init; } = "month";

    /// <summary>True for one-time/lifetime payments (no recurring billing).</summary>
    public bool IsOneTime { get; init; }

    /// <summary>Arbitrary key-value metadata.</summary>
    public Dictionary<string, string> Metadata { get; init; } = new();
}

/// <summary>
/// Result of creating a payment link.
/// </summary>
public record PaymentLinkResult
{
    /// <summary>The shareable payment link URL.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>Gateway link identifier.</summary>
    public string LinkId { get; init; } = string.Empty;
}

#endregion

#region Customer Portal (Self-Service Billing Management)

/// <summary>
/// Result of creating a customer portal session.
/// </summary>
public record PortalSessionResult
{
    /// <summary>URL to redirect the customer to for billing management.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>Gateway session identifier.</summary>
    public string SessionId { get; init; } = string.Empty;
}

#endregion

#region Customer Management

/// <summary>
/// Result of creating a customer record in the gateway.
/// </summary>
public record CreateCustomerResult
{
    /// <summary>Gateway customer identifier (e.g., Stripe cus_xxx).</summary>
    public string CustomerId { get; init; } = string.Empty;
}

#endregion

#region Webhook Verification

/// <summary>
/// Result of verifying an incoming webhook payload.
/// </summary>
public record WebhookVerificationResult
{
    /// <summary>Whether the webhook signature is valid.</summary>
    public bool IsValid { get; init; }

    /// <summary>The event type (e.g., "checkout.session.completed", "invoice.paid").</summary>
    public string EventType { get; init; } = string.Empty;

    /// <summary>Unique event identifier for idempotent processing.</summary>
    public string EventId { get; init; } = string.Empty;

    /// <summary>The raw JSON payload for deserialization by the handler.</summary>
    public string RawJson { get; init; } = string.Empty;

    /// <summary>Metadata extracted from the event (e.g., subscriptionId, tenantId).</summary>
    public Dictionary<string, string> Metadata { get; init; } = new();
}

#endregion
