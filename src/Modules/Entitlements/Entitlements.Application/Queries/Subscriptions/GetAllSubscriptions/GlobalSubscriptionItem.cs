using Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries.Subscriptions.GetAllSubscriptions;

/// <summary>DTO for global subscription list items â€” includes TenantId (string) for frontend resolution.</summary>
/// <summary>
/// Represents the GlobalSubscriptionItem type.
/// </summary>
public sealed record GlobalSubscriptionItem(
    string Id,
    string TenantId,
    string TenantName,
    string EditionId,
    string EditionName,
    string Type,
    string Status,
    DateTime StartDate,
    DateTime? EndDate,
    string ExpiryBehavior,
    bool IsDowngraded,
    DateTime CreatedAt,
    string Currency,
    decimal TotalAmount,
    decimal TotalAmountUsd,
    decimal ExchangeRateToUsd,
    decimal BaseAmount,
    decimal AdjustmentAmount,
    // â”€â”€ Promotion â”€â”€
    string? AppliedPromotionName,
    decimal PromotionDiscount,
    // â”€â”€ Refund â”€â”€
    string? RefundType,
    decimal? RefundAmount,
    DateTime? RefundedAt,
    string? RefundReason
);
