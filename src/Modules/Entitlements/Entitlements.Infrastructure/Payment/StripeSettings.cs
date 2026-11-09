namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Configuration settings for Stripe payment gateway.
/// Bound from appsettings.json section "Stripe".
///
/// IMPORTANT: All URL defaults are for local development only.
/// In production, these MUST be overridden via appsettings.json or environment variables.
/// </summary>
public class StripeSettings
{
    /// <summary>appsettings.json section name.</summary>
    public const string SectionName = "Stripe";

    /// <summary>Stripe secret API key (sk_test_... or sk_live_...).</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Stripe publishable key (pk_test_... or pk_live_...) — used by frontend.</summary>
    public string PublishableKey { get; set; } = string.Empty;

    /// <summary>Stripe webhook signing secret (whsec_...) for HMAC verification.</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>Default success redirect URL after checkout. Override in appsettings.json for production.</summary>
    public string SuccessUrl { get; set; } =
        "http://localhost:3000/billing/success?session_id={CHECKOUT_SESSION_ID}";

    /// <summary>Default cancel redirect URL if user abandons checkout. Override in appsettings.json for production.</summary>
    public string CancelUrl { get; set; } = "http://localhost:3000/billing/cancel";

    /// <summary>Default return URL from customer portal. Override in appsettings.json for production.</summary>
    public string PortalReturnUrl { get; set; } = "http://localhost:3000/billing";

    // ── Stripe Connect ──

    /// <summary>Separate webhook signing secret for Connect events (whsec_connect_...).</summary>
    public string ConnectWebhookSecret { get; set; } = string.Empty;

    /// <summary>Connect account type: "Express" or "Standard". Default Express.</summary>
    public string ConnectAccountType { get; set; } = "Express";

    /// <summary>Default payout delay in days for new Connect accounts. Default 7 (industry standard).</summary>
    public int PayoutDelayDays { get; set; } = 7;

    /// <summary>Return URL after Connect onboarding. Override in appsettings.json for production.</summary>
    public string ConnectOnboardingReturnUrl { get; set; } =
        "http://localhost:3000/entitlements/stripe-connect?status=complete";

    /// <summary>Refresh URL if Connect onboarding link expires.</summary>
    public string ConnectOnboardingRefreshUrl { get; set; } =
        "http://localhost:3000/entitlements/stripe-connect?status=refresh";

    /// <summary>
    /// Prefix for Stripe metadata keys (e.g. "scripe" → "scr_tenant_id").
    /// Must match the prefix used in webhook handlers to ensure producer–consumer parity.
    /// Defaults to "scripe" — change via appsettings.json for rebranded deployments.
    /// </summary>
    public string MetadataPrefix { get; set; } = "scripe";

    /// <summary>Whether Stripe Connect is independently enabled (separate from main Stripe billing).</summary>
    public bool ConnectEnabled { get; set; } = true;

    /// <summary>Maximum webhook payload size in bytes. Default 1MB — DoS protection (OWASP A04).</summary>
    public int MaxWebhookPayloadBytes { get; set; } = 1_048_576;

    /// <summary>Webhook event tolerance window in seconds. Default 300 (5 min) — replay protection (OWASP A07).</summary>
    public int WebhookToleranceSeconds { get; set; } = 300;

    /// <summary>Whether Stripe integration is enabled. If false, gateway operations will throw.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Validates that non-development deployments have overridden ALL default localhost URLs.
    /// PCI DSS Req 6.3.2: Separate production config from development defaults.
    /// </summary>
    public bool HasProductionUrls =>
        !SuccessUrl.Contains("localhost")
        && !CancelUrl.Contains("localhost")
        && !PortalReturnUrl.Contains("localhost")
        && !ConnectOnboardingReturnUrl.Contains("localhost")
        && !ConnectOnboardingRefreshUrl.Contains("localhost");

    /// <summary>
    /// Validates all secrets are non-empty for production.
    /// PCI DSS Req 2.1: Change vendor-supplied defaults.
    /// </summary>
    public bool HasSecrets =>
        !string.IsNullOrEmpty(SecretKey)
        && !string.IsNullOrEmpty(WebhookSecret)
        && (!ConnectEnabled || !string.IsNullOrEmpty(ConnectWebhookSecret));
}
