

namespace Entitlements.Application.DTOs;

/// <summary>Response DTO for subscription details.</summary>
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
    // ── Pricing ──
    string Currency,
    decimal BaseAmount,
    decimal AdjustmentAmount,
    decimal TotalAmount,
    decimal TotalAmountUsd,
    decimal ExchangeRateToUsd,
    // ── Promotion ──
    string? AppliedPromotionName,
    decimal PromotionDiscount,
    // ── Refund ──
    string RefundType,
    decimal RefundAmount,
    DateTime? RefundedAt,
    string? RefundReason,
    // ── Stripe ──
    string? GatewayCustomerId,
    string? GatewaySubscriptionId
);

/// <summary>Response DTO for subscription list items.</summary>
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
    // ── Pricing ──
    string Currency,
    decimal BaseAmount,
    decimal AdjustmentAmount,
    decimal TotalAmount,
    decimal TotalAmountUsd,
    decimal ExchangeRateToUsd, // C4: was missing from list DTO
                               // ── Promotion ──
    string? AppliedPromotionName,
    decimal PromotionDiscount,
    // ── Refund ──
    string RefundType,
    decimal RefundAmount,
    DateTime? RefundedAt,
    string? RefundReason,
    // ── Stripe ──
    string? GatewayCustomerId,
    string? GatewaySubscriptionId
);
