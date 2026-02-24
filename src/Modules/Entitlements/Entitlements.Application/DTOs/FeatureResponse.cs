namespace Entitlements.Application.DTOs;

/// <summary>
/// Response DTO for feature details (GET by ID)
/// </summary>
public sealed record FeatureResponse(
    string Id,
    string Name,
    string ValueType,
    string DefaultValue,
    string Module,
    string? Description,
    bool IsSystem,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
