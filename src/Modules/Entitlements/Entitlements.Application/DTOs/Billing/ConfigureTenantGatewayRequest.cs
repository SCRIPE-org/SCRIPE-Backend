
using Core.Domain.Enums;

namespace Entitlements.Application.DTOs.Billing;

/// <summary>
/// Defines utility methods and parameters for the Configure Tenant Gateway Request component within the identity, billing, or system layers.
/// </summary>
public record ConfigureTenantGatewayRequest(
    PaymentGatewayType GatewayType,
    string ApiKey,
    string SecretKey,
    string? WebhookSecret,
    string? MerchantId,
    string? DisplayLabel,
    bool IsTestMode);
