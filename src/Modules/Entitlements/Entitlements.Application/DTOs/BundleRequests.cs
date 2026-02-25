namespace Entitlements.Application.DTOs;

/// <summary>Request DTO for creating a bundle.</summary>
public sealed record CreateBundleRequest(
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    List<PermissionRuleRequest>? PermissionRules,
    List<FeatureRuleRequest>? FeatureRules
);

/// <summary>Request DTO for updating a bundle.</summary>
public sealed record UpdateBundleRequest(
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    List<PermissionRuleRequest>? PermissionRules,
    List<FeatureRuleRequest>? FeatureRules
);

/// <summary>A permission grant/deny rule within a bundle.</summary>
public sealed record PermissionRuleRequest(string PermissionCode, string Mode);

/// <summary>A feature override rule within a bundle.</summary>
public sealed record FeatureRuleRequest(string FeatureName, string Value);
