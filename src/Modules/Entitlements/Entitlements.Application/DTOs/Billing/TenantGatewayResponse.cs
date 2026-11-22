using Core.Domain.Enums;

namespace Entitlements.Application.DTOs.Billing;

/// <summary>
/// Defines utility methods and parameters for the Tenant Gateway Response component within the identity, billing, or system layers.
/// </summary>
public record TenantGatewayResponse(
    Guid Id,
    PaymentGatewayType GatewayType,
    string? MerchantId,
    string? DisplayLabel,
    bool IsTestMode,
    bool IsActive,
    bool IsDefault,
    bool IsVerified,
    DateTime? LastVerifiedAt,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);
