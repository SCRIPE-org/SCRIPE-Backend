namespace Entitlements.Application.DTOs;

/// <summary>Response DTO for edition details.</summary>
public sealed record EditionResponse(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
    string? RecommendationLabels,
    bool IsSystem,
    bool IsRetired,
    string? CreatedByTenantId,
    string? FallbackEditionId,
    string? FallbackEditionName,
    string OverflowPolicy,
    List<EditionFeatureDto> Features,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    // ── Billing Controls ──
    bool AllowMonthly,
    bool AllowYearly,
    bool AllowLifetime,
    bool AllowTrial,
    int TrialDurationDays,
    bool TrialIsFree,
    int TrialDiscountPercent,
    int GracePeriodDays,
    int MaxActiveSubscriptions,
    int TierLevel,
    // ── Self-Service Controls ──
    bool IsSelfServiceEnabled,
    bool IsContactSalesOnly
);

/// <summary>Response DTO for edition list items.</summary>
public sealed record EditionListResponse(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Tagline,
    string? RecommendationLabels,
    bool IsSystem,
    bool IsRetired,
    string? FallbackEditionName,
    int FeatureCount,
    DateTime CreatedAt,
    decimal? BaseMonthlyPriceUsd,
    // ── Billing Controls ──
    bool AllowMonthly,
    bool AllowYearly,
    bool AllowLifetime,
    bool AllowTrial,
    int TierLevel,
    int MaxActiveSubscriptions,
    // ── Self-Service Controls ──
    bool IsSelfServiceEnabled,
    bool IsContactSalesOnly
);

/// <summary>DTO for a single feature value within an edition.</summary>
public sealed record EditionFeatureDto(
    string FeatureId,
    string FeatureName,
    string Value,
    string ValueType,
    string? Category,
    int SortOrder,
    string? DisplayNameEn,
    string? DisplayNameAr
);
