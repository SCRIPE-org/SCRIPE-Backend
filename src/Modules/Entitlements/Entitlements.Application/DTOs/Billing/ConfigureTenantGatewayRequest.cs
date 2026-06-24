
using Core.Domain.Enums;

namespace Entitlements.Application.DTOs.Billing;

/// <summary>
/// Data transfer object representing a configure tenant gateway request.
/// </summary>
public record ConfigureTenantGatewayRequest(
    PaymentGatewayType GatewayType,
    string ApiKey,
    string SecretKey,
    string? WebhookSecret,
    string? MerchantId,
    string? DisplayLabel,
    bool IsTestMode);
