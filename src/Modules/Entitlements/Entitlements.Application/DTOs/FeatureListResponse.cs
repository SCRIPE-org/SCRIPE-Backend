

namespace Entitlements.Application.DTOs;

/// <summary>
/// Response DTO for feature list items (GET all)
/// </summary>
public sealed record FeatureListResponse(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Category,
    int SortOrder,
    bool IsVisibleInUI,
    string ValueType,
    string DefaultValue,
    string Module,
    bool IsSystem,
    bool IsMarketingOnly,
    DateTime CreatedAt
);
