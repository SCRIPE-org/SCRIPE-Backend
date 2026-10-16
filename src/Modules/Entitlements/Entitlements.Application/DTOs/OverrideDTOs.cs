
using Entitlements.Domain.Entities;

namespace Entitlements.Application.DTOs;

/// <summary>Response DTO for a tenant feature override.</summary>
/// <summary>
/// Represents the FeatureOverrideResponse type.
/// </summary>
public sealed record FeatureOverrideResponse(
    string Id,
    string TenantId,
    string FeatureId,
    string FeatureName,
    string Value,
    string ValueType,
    string? Reason,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    // â”€â”€ Cost adjustment (from OverrideCostAdjustment, if any) â”€â”€
    decimal? CostAmountUsd,
    string? CostReason
);

/// <summary>DTO showing the resolved (effective) value of a feature for a tenant.</summary>
/// <summary>
/// Represents the ResolvedFeatureDto type.
/// </summary>
public sealed record ResolvedFeatureDto(
    string FeatureId,
    string Key,
    string NameEn,
    string NameAr,
    string ValueType,
    string EffectiveValue,
    string Source // "Default", "Edition", "Override"
);
