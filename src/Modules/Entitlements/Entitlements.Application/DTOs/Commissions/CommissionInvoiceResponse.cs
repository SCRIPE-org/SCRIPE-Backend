
using Core.Domain.Enums;

namespace Entitlements.Application.DTOs;

public record CommissionInvoiceResponse(
    Guid Id,
    Guid TenantId,
    string InvoiceNumber,
    DateTime PeriodStart,
    DateTime PeriodEnd,
    decimal TotalCommission,
    string Currency,
    string Status,
    DateTime? DueDate,
    DateTime? PaidAt,
    PaymentGatewayType ChargeGateway,
    string? ChargeGatewayTxId,
    int AutoChargeAttempts,
    DateTime? LastChargeAttemptAt,
    string? LastChargeFailureReason,
    DateTime? NextRetryAt,
    string Trigger,
    string? Notes,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);
