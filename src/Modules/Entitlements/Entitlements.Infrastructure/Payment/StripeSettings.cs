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
    public string SuccessUrl { get; set; } = "http://localhost:3000/billing/success?session_id={CHECKOUT_SESSION_ID}";

    /// <summary>Default cancel redirect URL if user abandons checkout. Override in appsettings.json for production.</summary>
    public string CancelUrl { get; set; } = "http://localhost:3000/billing/cancel";

    /// <summary>Default return URL from customer portal. Override in appsettings.json for production.</summary>
    public string PortalReturnUrl { get; set; } = "http://localhost:3000/billing";

    /// <summary>Whether Stripe integration is enabled. If false, gateway operations will throw.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>
    /// Validates that non-development deployments have overridden the default localhost URLs.
    /// Call during startup in production environments.
    /// </summary>
    public bool HasProductionUrls =>
        !SuccessUrl.Contains("localhost") &&
        !CancelUrl.Contains("localhost") &&
        !PortalReturnUrl.Contains("localhost");
}

