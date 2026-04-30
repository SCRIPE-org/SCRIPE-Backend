using Core.Domain.Enums;

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Scoped context holding the current tenant's overridden payment gateway credentials.
/// If populated, the HTTP clients (PayPalHttpClient, PaymobHttpClient) will use these
/// credentials instead of the global appsettings configurations.
/// </summary>
public interface ITenantPaymentGatewayContext
{
    /// <summary>
    /// Gets a value indicating whether a tenant override is currently active.
    /// </summary>
    bool HasOverride { get; }

    /// <summary>
    /// The gateway type (e.g., PayPal, Paymob).
    /// </summary>
    PaymentGatewayType GatewayType { get; }

    /// <summary>
    /// The overridden client ID or public key.
    /// </summary>
    string ClientId { get; }

    /// <summary>
    /// The overridden secret key.
    /// </summary>
    string SecretKey { get; }

    /// <summary>
    /// The overridden webhook ID or signing secret.
    /// </summary>
    string WebhookId { get; }

    /// <summary>
    /// Sets the override credentials for the current request context.
    /// </summary>
    void SetOverride(PaymentGatewayType type, string clientId, string secretKey, string webhookId);
    
    /// <summary>
    /// Clears any active overrides.
    /// </summary>
    void Clear();
}
