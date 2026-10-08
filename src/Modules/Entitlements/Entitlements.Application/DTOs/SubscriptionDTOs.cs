

namespace Entitlements.Application.DTOs;

/// <summary>Response DTO for subscription details.</summary>
/// <summary>
/// Represents the SubscriptionResponse type.
/// </summary>
public sealed record SubscriptionResponse(
    string Id,
    string TenantId,
    string EditionId,
    string EditionName,
    string Type,
    string Status,
    DateTime StartDate,
    DateTime? EndDate,
    DateTime? TrialEndsAt,
    DateTime? GracePeriodEndsAt,
    string ExpiryBehavior,
    string? FallbackEditionName,
    bool IsDowngraded,
    string? DowngradedFromEditionName,
    string? DowngradedFromType,
    DateTime? DowngradedAt,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    // â”€â”€ Pricing â”€â”€
    string Currency,
    decimal BaseAmount,
    decimal AdjustmentAmount,
    decimal TotalAmount,
    decimal TotalAmountUsd,
    decimal ExchangeRateToUsd,
    // â”€â”€ Promotion â”€â”€
    string? AppliedPromotionName,
    decimal PromotionDiscount,
    // â”€â”€ Refund â”€â”€
    string RefundType,
    decimal RefundAmount,
    DateTime? RefundedAt,
    string? RefundReason,
    // â”€â”€ Stripe â”€â”€
    string? GatewayCustomerId,
    string? GatewaySubscriptionId
);

/// <summary>Response DTO for subscription list items.</summary>
/// <summary>
/// Represents the SubscriptionListResponse type.
/// </summary>
public sealed record SubscriptionListResponse(
    string Id,
    string TenantId,
    string EditionId,
    string EditionName,
    string Type,
    string Status,
    DateTime StartDate,
    DateTime? EndDate,
    string ExpiryBehavior,
    string? FallbackEditionName,
    bool IsDowngraded,
    string? DowngradedFromEditionName,
    string? DowngradedFromType,
    DateTime? DowngradedAt,
    DateTime CreatedAt,
    // â”€â”€ Pricing â”€â”€
    string Currency,
    decimal BaseAmount,
    decimal AdjustmentAmount,
    decimal TotalAmount,
    decimal TotalAmountUsd,
    decimal ExchangeRateToUsd, // C4: was missing from list DTO
                               // â”€â”€ Promotion â”€â”€
    string? AppliedPromotionName,
    decimal PromotionDiscount,
    // â”€â”€ Refund â”€â”€
    string RefundType,
    decimal RefundAmount,
    DateTime? RefundedAt,
    string? RefundReason,
    // â”€â”€ Stripe â”€â”€
    string? GatewayCustomerId,
    string? GatewaySubscriptionId
);
