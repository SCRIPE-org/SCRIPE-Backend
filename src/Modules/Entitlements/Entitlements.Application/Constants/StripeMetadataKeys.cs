using Core.Application.Settings;

namespace Entitlements.Application.Constants;

/// <summary>
/// Centralized Stripe metadata key definitions.
/// Both checkout session creators (Application) and webhook handlers (Application + Infrastructure)
/// use these keys to ensure producer–consumer parity.
///
/// The key prefix is derived from <see cref="BrandingSettings.MetricsPrefix"/> (defaults to "scripe"),
/// keeping metadata consistent with the platform identity and rebrandable via appsettings.json.
///
/// Example: prefix "scripe" → "scr_subscription_id", "scr_tenant_id", etc.
/// </summary>
public static class StripeMetadataKeys
{
    // ── Core Correlation Keys ──

    /// <summary>Maps to the internal Subscription GUID for webhook correlation.</summary>
    public static string SubscriptionId(string prefix) => $"{prefix}_subscription_id";

    /// <summary>Maps to the CustomerAccountSubscription GUID for Tier 2 (end-user) webhook correlation.</summary>
    public static string CustomerAccountSubscriptionId(string prefix) => $"{prefix}_user_sub_id";

    /// <summary>Maps to the Tenant GUID who owns this checkout/payment.</summary>
    public static string TenantId(string prefix) => $"{prefix}_tenant_id";

    /// <summary>Maps to the Edition GUID associated with the checkout.</summary>
    public static string EditionId(string prefix) => $"{prefix}_edition_id";

    /// <summary>Billing cycle label (Monthly, Yearly, Lifetime).</summary>
    public static string BillingCycle(string prefix) => $"{prefix}_billing_cycle";

    /// <summary>ISO currency code used by the server-side price resolver.</summary>
    public static string Currency(string prefix) => $"{prefix}_currency";

    /// <summary>Checkout flow marker used to route webhook fulfillment safely.</summary>
    public static string CheckoutFlow(string prefix) => $"{prefix}_checkout_flow";

    /// <summary>Maps to PendingSignupSession.Id for direct pre-registration checkout.</summary>
    public static string PendingSignupSessionId(string prefix) =>
        $"{prefix}_pending_signup_session_id";

    /// <summary>Direct public signup checkout flow marker.</summary>
    public const string DirectSignupFlow = "direct_signup";

    // ── Promotion Audit Trail ──

    /// <summary>Original pre-discount amount (for promo audit).</summary>
    public static string OriginalAmount(string prefix) => $"{prefix}_original_amount";

    /// <summary>Discount amount applied by promotion.</summary>
    public static string DiscountAmount(string prefix) => $"{prefix}_discount_amount";

    /// <summary>Name of the promotion applied.</summary>
    public static string PromotionName(string prefix) => $"{prefix}_promotion_name";

    // ── Platform Identity (value, not key) ──

    /// <summary>
    /// Metadata key for the platform identifier tag.
    /// The VALUE should be <see cref="BrandingSettings.PlatformName"/>.ToLowerInvariant().
    /// </summary>
    public const string PlatformKey = "platform";

    // NOTE (R9): the self-service signupRef is NEVER sent to or read from Stripe.
    // Signup correlation uses the checkout session ID matched against
    // TenantSubscription.GatewayCheckoutSessionId / SignupSession.ActiveCheckoutSessionId.
}
