namespace Entitlements.Application.DTOs;

/// <summary>
/// Response DTO for feature list items (GET all)
/// </summary>
public sealed record FeatureListResponse(
    string Id,
    string Name,
    string ValueType,
    string DefaultValue,
    string Module,
    bool IsSystem,
    DateTime CreatedAt
);
