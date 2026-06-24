
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;

namespace Entitlements.Infrastructure.Services;

/// <summary>
/// Defines the Tenant Payment Gateway Context type in the Entitlements module.
/// </summary>
public class TenantPaymentGatewayContext : ITenantPaymentGatewayContext
{
    public bool HasOverride { get; private set; }
    public PaymentGatewayType GatewayType { get; private set; }
    public string ClientId { get; private set; } = string.Empty;
    public string SecretKey { get; private set; } = string.Empty;
    public string WebhookId { get; private set; } = string.Empty;

    public void SetOverride(PaymentGatewayType type, string clientId, string secretKey, string webhookId)
    {
        HasOverride = true;
        GatewayType = type;
        ClientId = clientId;
        SecretKey = secretKey;
        WebhookId = webhookId;
    }

    public void Clear()
    {
        HasOverride = false;
        GatewayType = default;
        ClientId = string.Empty;
        SecretKey = string.Empty;
        WebhookId = string.Empty;
    }
}
