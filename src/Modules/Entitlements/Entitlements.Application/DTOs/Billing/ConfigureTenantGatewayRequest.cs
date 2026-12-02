using AstraFlow.Security;
using Core.Domain.Enums;

namespace Entitlements.Application.DTOs.Billing;

/// <summary>
/// Defines utility methods and parameters for the Configure Tenant Gateway Request component within the identity, billing, or system layers.
/// </summary>
public record ConfigureTenantGatewayRequest(
    PaymentGatewayType GatewayType,
    [property: AstraSensitive] string ApiKey,
    [property: AstraSensitive] string SecretKey,
    [property: AstraSensitive] string? WebhookSecret,
    string? MerchantId,
    string? DisplayLabel,
    bool IsTestMode
);
