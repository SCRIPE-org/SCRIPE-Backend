

namespace Entitlements.Application.DTOs;

/// <summary>
/// A tenant's resolved feature value — the final effective value after layering
/// Edition defaults → EditionFeature values → TenantFeatureOverrides.
/// </summary>
public sealed record TenantEffectiveFeatureResponse(
    string FeatureId,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string ValueType,
    string EditionValue,
    string? OverrideValue,
    string EffectiveValue,
    string? Category,
    string? Module,
    bool HasOverride
);
