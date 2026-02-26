namespace Entitlements.Application.DTOs;

/// <summary>Response DTO for edition details.</summary>
public sealed record EditionResponse(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    bool IsSystem,
    bool IsRetired,
    string? CreatedByTenantId,
    List<EditionFeatureDto> Features,
    List<EditionBundleDto> Bundles,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

/// <summary>Response DTO for edition list items.</summary>
public sealed record EditionListResponse(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    bool IsSystem,
    bool IsRetired,
    int FeatureCount,
    DateTime CreatedAt
);

/// <summary>DTO for a single feature value within an edition.</summary>
public sealed record EditionFeatureDto(
    string FeatureId,
    string FeatureName,
    string Value,
    string ValueType
);

/// <summary>DTO for a bundle attached to an edition.</summary>
public sealed record EditionBundleDto(
    string BundleId,
    string BundleName,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    int PermissionRuleCount,
    int FeatureRuleCount
);
