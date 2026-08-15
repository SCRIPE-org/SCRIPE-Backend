
using Core.Domain.Enums;

namespace Entitlements.Application.DTOs;

/// <summary>
/// Defines utility methods and parameters for the Commission Invoice Response component within the identity, billing, or system layers.
/// </summary>
public record CommissionInvoiceResponse(
    string Id,
    string TenantId,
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
