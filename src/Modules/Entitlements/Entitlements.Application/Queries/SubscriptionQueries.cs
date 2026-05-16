using Core.Application.Common;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;

namespace Entitlements.Application.Queries;

/// <summary>Get all subscriptions for a tenant (including history).</summary>
public sealed record GetTenantSubscriptionsQuery(string TenantId)
    : IRequest<Result<List<SubscriptionListResponse>>>;

/// <summary>Get a specific subscription by ID.</summary>
public sealed record GetSubscriptionByIdQuery(string Id) : IRequest<Result<SubscriptionResponse>>;

/// <summary>Get all active subscriptions across all tenants (for subscriptions overview).</summary>
public sealed record GetAllSubscriptionsQuery() : IRequest<Result<List<GlobalSubscriptionItem>>>;

/// <summary>DTO for global subscription list items — includes TenantId (string) for frontend resolution.</summary>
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
    // ── Promotion ──
    string? AppliedPromotionName,
    decimal PromotionDiscount,
    // ── Refund ──
    string? RefundType,
    decimal? RefundAmount,
    DateTime? RefundedAt,
    string? RefundReason
);
