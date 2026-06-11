

namespace Entitlements.Infrastructure.Payment;

/// <summary>
/// Configuration settings for Paymob payment gateway (MENA region).
/// Bound from appsettings.json section "Paymob".
/// </summary>
public class PaymobSettings
{
    public const string SectionName = "Paymob";

    /// <summary>Whether Paymob integration is enabled.</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>Paymob API Key (from Paymob Dashboard).</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Paymob HMAC Secret for webhook signature verification.</summary>
    public string HmacSecret { get; set; } = string.Empty;

    /// <summary>Card payment integration ID.</summary>
    public string IntegrationId { get; set; } = string.Empty;

    /// <summary>Mobile wallet integration ID (optional).</summary>
    public string WalletIntegrationId { get; set; } = string.Empty;

    /// <summary>Hosted checkout iframe ID.</summary>
    public string IframeId { get; set; } = string.Empty;

    /// <summary>Supported currencies for Paymob (MENA region focus).</summary>
    public string[] SupportedCurrencies { get; set; } = ["EGP", "SAR", "AED", "PKR", "USD"];

    /// <summary>Success redirect URL after Paymob payment.</summary>
    public string SuccessUrl { get; set; } = "http://localhost:3000/billing/success";

    /// <summary>Cancel redirect URL if user abandons Paymob checkout.</summary>
    public string CancelUrl { get; set; } = "http://localhost:3000/billing/cancel";

    /// <summary>Paymob API base URL.</summary>
    public string BaseUrl { get; set; } = "https://accept.paymob.com/api";

    /// <summary>Paymob Intention API base URL (V2).</summary>
    public string IntentionBaseUrl { get; set; } = "https://accept.paymob.com/v1/intention/";

    /// <summary>Maximum webhook payload size in bytes. Default 1MB.</summary>
    public int MaxWebhookPayloadBytes { get; set; } = 1_048_576;

    /// <summary>Validates all secrets are configured.</summary>
    public bool HasSecrets =>
        !string.IsNullOrEmpty(ApiKey) &&
        !string.IsNullOrEmpty(HmacSecret) &&
        !string.IsNullOrEmpty(IntegrationId);

    /// <summary>Validates production URLs are set.</summary>
    public bool HasProductionUrls =>
        !SuccessUrl.Contains("localhost") &&
        !CancelUrl.Contains("localhost");

    /// <summary>Check if a currency is supported by Paymob.</summary>
    public bool IsCurrencySupported(string currency) =>
        SupportedCurrencies.Contains(currency, StringComparer.OrdinalIgnoreCase);
}
