
using Core.Domain.Enums;

namespace Entitlements.Application.DTOs.Billing;

public record ConfigureTenantGatewayRequest(
    PaymentGatewayType GatewayType,
    string ApiKey,
    string SecretKey,
    string? WebhookSecret,
    string? MerchantId,
    string? DisplayLabel,
    bool IsTestMode);
