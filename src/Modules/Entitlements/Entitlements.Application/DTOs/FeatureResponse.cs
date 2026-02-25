namespace Entitlements.Application.DTOs;

/// <summary>
/// Response DTO for feature details (GET by ID)
/// </summary>
public sealed record FeatureResponse(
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
    string? Description,
    bool IsSystem,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
