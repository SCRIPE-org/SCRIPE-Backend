namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Stripe configuration settings. Bound from appsettings.json "Stripe" section.
/// All keys have CHANGE_ME placeholder values — operator must fill with real keys.
/// </summary>
public class StripeSettings
{
    public const string SectionName = "Stripe";

    /// <summary>Stripe Secret Key (sk_test_... or sk_live_...).</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Stripe Publishable Key (pk_test_... or pk_live_...).</summary>
    public string PublishableKey { get; set; } = string.Empty;

    /// <summary>Webhook endpoint signing secret for platform webhooks.</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>Webhook endpoint signing secret for Connect webhooks.</summary>
    public string ConnectWebhookSecret { get; set; } = string.Empty;

    /// <summary>Whether to enable Stripe Tax for automatic tax calculation.</summary>
    public bool EnableTax { get; set; } = true;

    /// <summary>Tax behavior: "exclusive" or "inclusive".</summary>
    public string TaxBehavior { get; set; } = "exclusive";

    /// <summary>Default currency code (lowercase).</summary>
    public string DefaultCurrency { get; set; } = "usd";

    /// <summary>Checkout success URL template. {CHECKOUT_SESSION_ID} is replaced by Stripe.</summary>
    public string SuccessUrl { get; set; } = "{BaseUrl}/billing/success?session_id={CHECKOUT_SESSION_ID}";

    /// <summary>Checkout cancel URL template.</summary>
    public string CancelUrl { get; set; } = "{BaseUrl}/billing/cancel";

    /// <summary>Platform fee configuration for Stripe Connect.</summary>
    public PlatformFeeSettings PlatformFee { get; set; } = new();

    /// <summary>Whether Stripe integration is enabled. When false, uses NoOp gateway.</summary>
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Platform commission fee settings for Stripe Connect transactions.
/// Applied as application_fee_amount during connected checkout.
/// </summary>
public class PlatformFeeSettings
{
    /// <summary>Default commission percentage (e.g., 10 = 10%).</summary>
    public decimal DefaultPercent { get; set; } = 10m;

    /// <summary>Default fixed commission in cents (e.g., 30 = $0.30).</summary>
    public decimal DefaultFixedCents { get; set; }

    /// <summary>Minimum charge amount in cents (below this, no fee taken).</summary>
    public int MinimumChargeCents { get; set; } = 50;
}
