using Core.Domain.Enums;

namespace Entitlements.Application.DTOs;

public record CommissionLedgerResponse(
    Guid Id,
    Guid TenantId,
    Guid UserSubscriptionId,
    Guid? PaymentTransactionId,
    Guid? CommissionInvoiceId,
    PaymentGatewayType Gateway,
    string GatewayTransactionId,
    decimal GrossAmount,
    decimal CommissionRate,
    decimal CommissionAmount,
    string Currency,
    string Status,
    string? Notes,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);
