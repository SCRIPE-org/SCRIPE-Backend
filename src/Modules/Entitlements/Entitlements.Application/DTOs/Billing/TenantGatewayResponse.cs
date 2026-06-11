
using Core.Domain.Enums;

namespace Entitlements.Application.DTOs.Billing;

public record TenantGatewayResponse(
    Guid Id,
    PaymentGatewayType GatewayType,
    string? MerchantId,
    string? DisplayLabel,
    bool IsTestMode,
    bool IsActive,
    bool IsDefault,
    bool IsVerified,
    DateTime CreatedAt,
    DateTime? UpdatedAt);
