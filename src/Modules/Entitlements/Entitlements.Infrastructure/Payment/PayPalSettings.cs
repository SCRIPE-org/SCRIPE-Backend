

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Configuration settings for PayPal payment gateway.
/// Bound from appsettings.json section "PayPal".
/// </summary>
public class PayPalSettings
{
    public const string SectionName = "PayPal";

    /// <summary>Whether PayPal integration is enabled.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>PayPal REST API Client ID (from PayPal Developer Dashboard).</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>PayPal REST API Client Secret.</summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>PayPal Webhook ID for webhook signature verification.</summary>
    public string WebhookId { get; set; } = string.Empty;

    /// <summary>Use PayPal Sandbox (true) or Live (false). Default: Sandbox.</summary>
    public bool UseSandbox { get; set; } = true;

    /// <summary>Success redirect URL after PayPal approval.</summary>
    public string SuccessUrl { get; set; } = "http://localhost:3000/billing/success";

    /// <summary>Cancel redirect URL if user abandons PayPal checkout.</summary>
    public string CancelUrl { get; set; } = "http://localhost:3000/billing/cancel";

    /// <summary>PayPal metadata prefix for order/subscription fields.</summary>
    public string MetadataPrefix { get; set; } = "scripe";

    /// <summary>PayPal API base URL (resolved from UseSandbox).</summary>
    public string BaseUrl => UseSandbox
        ? "https://api-m.sandbox.paypal.com"
        : "https://api-m.paypal.com";

    /// <summary>Maximum webhook payload size in bytes. Default 1MB.</summary>
    public int MaxWebhookPayloadBytes { get; set; } = 1_048_576;

    /// <summary>Validates all secrets are configured.</summary>
    public bool HasSecrets =>
        !string.IsNullOrEmpty(ClientId) &&
        !string.IsNullOrEmpty(ClientSecret) &&
        !string.IsNullOrEmpty(WebhookId);

    /// <summary>Validates production URLs are set.</summary>
    public bool HasProductionUrls =>
        !SuccessUrl.Contains("localhost") &&
        !CancelUrl.Contains("localhost");
}
