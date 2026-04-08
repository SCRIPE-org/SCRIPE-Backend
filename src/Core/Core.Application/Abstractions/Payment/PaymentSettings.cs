namespace Core.Application.Abstractions.Payment;

/// <summary>
/// Provider-agnostic payment configuration.
/// Each provider has its own settings class inheriting from this.
/// Bind to "Payment" section in appsettings.json.
/// </summary>
public class PaymentSettings
{
    public const string SectionName = "Payment";

    /// <summary>Active payment provider (Stripe, PayPal, Paymob, Manual, etc.)</summary>
    public PaymentProvider Provider { get; set; } = PaymentProvider.Stripe;

    /// <summary>Stripe-specific settings</summary>
    public StripeProviderSettings Stripe { get; set; } = new();

    /// <summary>PayPal-specific settings</summary>
    public PayPalProviderSettings PayPal { get; set; } = new();

    /// <summary>Paymob-specific settings (MENA region)</summary>
    public PaymobProviderSettings Paymob { get; set; } = new();

    /// <summary>Platform fee percentage (0-100). Applied to connected account charges.</summary>
    public decimal PlatformFeePercent { get; set; } = 10;

    /// <summary>Fixed platform fee in smallest currency unit (e.g., cents)</summary>
    public decimal PlatformFeeFixed { get; set; } = 0;

    /// <summary>Enable automatic tax calculation (requires provider support)</summary>
    public bool EnableTax { get; set; } = false;

    /// <summary>Supported currencies (ISO 4217). Empty = all currencies.</summary>
    public List<string> SupportedCurrencies { get; set; } = new() { "usd", "eur", "gbp", "egp", "sar", "aed" };

    /// <summary>Webhook URL base (auto-detected in most cases)</summary>
    public string? WebhookBaseUrl { get; set; }
}

/// <summary>Stripe-specific provider settings</summary>
public class StripeProviderSettings
{
    /// <summary>Stripe secret API key (sk_live_... or sk_test_...)</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Stripe publishable key (pk_live_... or pk_test_...)</summary>
    public string PublishableKey { get; set; } = string.Empty;

    /// <summary>Webhook signing secret (whsec_...)</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>Enable Stripe Tax (automatic tax calculation)</summary>
    public bool EnableTax { get; set; } = false;

    /// <summary>Enable Stripe Connect for tenant billing</summary>
    public bool EnableConnect { get; set; } = false;
}

/// <summary>PayPal-specific provider settings</summary>
public class PayPalProviderSettings
{
    /// <summary>PayPal Client ID</summary>
    public string ClientId { get; set; } = string.Empty;

    /// <summary>PayPal Client Secret</summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>Use sandbox environment (true for testing)</summary>
    public bool UseSandbox { get; set; } = true;

    /// <summary>Webhook ID for signature verification</summary>
    public string WebhookId { get; set; } = string.Empty;
}

/// <summary>Paymob-specific provider settings (Egypt/MENA region)</summary>
public class PaymobProviderSettings
{
    /// <summary>Paymob API key</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Card payment integration ID</summary>
    public string CardIntegrationId { get; set; } = string.Empty;

    /// <summary>Mobile wallet integration ID (optional)</summary>
    public string? WalletIntegrationId { get; set; }

    /// <summary>HMAC secret for webhook verification</summary>
    public string HmacSecret { get; set; } = string.Empty;

    /// <summary>Iframe ID for hosted checkout</summary>
    public string IframeId { get; set; } = string.Empty;
}
