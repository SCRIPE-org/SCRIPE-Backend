namespace Entitlements.Application.DTOs;

/// <summary>Response DTO for bundle list items.</summary>
public sealed record BundleListResponse(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string Scope,
    bool IsSystem,
    bool IsRetired,
    int PermissionRuleCount,
    int FeatureRuleCount,
    DateTime CreatedAt
);

/// <summary>Response DTO for bundle detail.</summary>
public sealed record BundleResponse(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string Scope,
    string? CreatedByTenantId,
    bool IsSystem,
    bool IsRetired,
    List<BundlePermissionRuleDto> PermissionRules,
    List<BundleFeatureRuleDto> FeatureRules,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

/// <summary>DTO for a permission rule within a bundle.</summary>
public sealed record BundlePermissionRuleDto(string Id, string PermissionCode, string Mode);

/// <summary>DTO for a feature rule within a bundle.</summary>
public sealed record BundleFeatureRuleDto(string Id, string FeatureName, string Value);
