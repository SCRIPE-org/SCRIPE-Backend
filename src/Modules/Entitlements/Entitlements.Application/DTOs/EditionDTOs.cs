namespace Entitlements.Application.DTOs;

/// <summary>Response DTO for edition details (includes full prices array).</summary>
/// <summary>
/// Represents the EditionResponse type.
/// </summary>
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
    /// <summary>All prices for this edition (multi-currency Ã— billing cycle).</summary>
    List<EditionPriceResponse> Prices,
    /// <summary>Convenience: USD monthly price (null = free or contact-sales).</summary>
    decimal? BaseMonthlyPriceUsd,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    // â”€â”€ Category â”€â”€
    string? EditionCategoryId,
    string? Category,
    // â”€â”€ Billing Controls â”€â”€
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
    // â”€â”€ Self-Service Controls â”€â”€
    bool IsSelfServiceEnabled,
    bool IsContactSalesOnly,
    /// <summary>True when the edition has no billing cycles enabled — it is permanently free.</summary>
    bool IsFree,
    /// <summary>Scope of the edition: "Commercial" or "Internal".</summary>
    string Scope = "Commercial"
);

/// <summary>Response DTO for edition list items.</summary>
/// <summary>
/// Represents the EditionListResponse type.
/// </summary>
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
    // â”€â”€ Category â”€â”€
    string? EditionCategoryId,
    string? Category,
    // â”€â”€ Billing Controls â”€â”€
    bool AllowMonthly,
    bool AllowYearly,
    bool AllowLifetime,
    bool AllowTrial,
    int TierLevel,
    int MaxActiveSubscriptions,
    // â”€â”€ Self-Service Controls â”€â”€
    bool IsSelfServiceEnabled,
    bool IsContactSalesOnly,
    /// <summary>True when the edition has no billing cycles enabled — it is permanently free.</summary>
    bool IsFree,
    /// <summary>Scope of the edition: "Commercial" or "Internal".</summary>
    string Scope = "Commercial"
);

/// <summary>DTO for a single feature value within an edition.</summary>
/// <summary>
/// Represents the EditionFeatureDto type.
/// </summary>
public sealed record EditionFeatureDto(
    string FeatureId,
    string FeatureName,
    string Value,
    string ValueType,
    string? Category,
    int SortOrder,
    string? DisplayNameEn,
    string? DisplayNameAr,
    /// <summary>Per-edition display label override (English). When set, shown instead of feature name + value on plan cards.</summary>
    string? DisplayLabelEn,
    /// <summary>Per-edition display label override (Arabic).</summary>
    string? DisplayLabelAr,
    /// <summary>If true, this feature is for marketing display only (not enforced at runtime).</summary>
    bool IsMarketingOnly,
    /// <summary>When true, this feature appears in the plan card's "top features" highlight list.</summary>
    bool IsHighlight = false,
    /// <summary>Sort order for highlighted features on plan cards (lower = higher priority).</summary>
    int HighlightOrder = 0
);
