

namespace Entitlements.Application.DTOs;

// ──────────────────────────────────────────────────────────────────
// TENANT PLAN PROMOTION DTOs
// ──────────────────────────────────────────────────────────────────

/// <summary>Full detail response for a tenant plan promotion.</summary>
public sealed record TenantPlanPromotionResponse(
    string Id,
    string TenantId,
    string? TenantPlanId,
    string? PlanName,
    string Code,
    string? Description,
    string DiscountType,
    decimal DiscountValue,
    int? MaxRedemptions,
    int CurrentRedemptions,
    DateTime StartsAt,
    DateTime? ExpiresAt,
    bool IsActive,
    decimal? MinimumAmount,
    string? ApplicableCycles,
    bool IsAutoApplied,
    bool IsStackable,
    bool IsValid,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

/// <summary>Lightweight list item for the promotions table.</summary>
public sealed record TenantPlanPromotionListResponse(
    string Id,
    string Code,
    string? PlanName,
    string DiscountType,
    decimal DiscountValue,
    int? MaxRedemptions,
    int CurrentRedemptions,
    DateTime StartsAt,
    DateTime? ExpiresAt,
    bool IsActive,
    bool IsAutoApplied,
    bool IsValid,
    DateTime CreatedAt
);

/// <summary>Request body for creating a new promotion.</summary>
public sealed record CreateTenantPlanPromotionRequest(
    string? TenantPlanId = null,
    string Code = "",
    string? Description = null,
    string DiscountType = "Percentage",
    decimal DiscountValue = 0,
    int? MaxRedemptions = null,
    DateTime? StartsAt = null,
    DateTime? ExpiresAt = null,
    decimal? MinimumAmount = null,
    string? ApplicableCycles = null,
    bool IsAutoApplied = false,
    bool IsStackable = false
);

/// <summary>Request body for updating an existing promotion.</summary>
public sealed record UpdateTenantPlanPromotionRequest(
    string? TenantPlanId,
    string Code,
    string? Description,
    string DiscountType,
    decimal DiscountValue,
    int? MaxRedemptions,
    DateTime StartsAt,
    DateTime? ExpiresAt,
    bool IsActive,
    decimal? MinimumAmount,
    string? ApplicableCycles,
    bool IsAutoApplied,
    bool IsStackable
)
{ public byte[]? RowVersion { get; set; } }

/// <summary>Request body for validating a promo code (end-user facing).</summary>
public sealed record ValidatePromotionCodeRequest(
    string Code,
    string? TenantPlanId = null
);
