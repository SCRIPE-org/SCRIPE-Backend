

namespace Entitlements.Application.DTOs;

// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// TENANT FEATURE DEFINITION DTOs
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>Full detail response for a tenant feature definition.</summary>
/// <summary>
/// Represents the TenantFeatureDefinitionResponse type.
/// </summary>
public sealed record TenantFeatureDefinitionResponse(
    string Id,
    string TenantId,
    string Key,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string ValueType,
    string DefaultValue,
    string? Category,
    string? Description,
    int SortOrder,
    bool IsActive,
    int PlanUsageCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

/// <summary>Lightweight list item for the feature definitions table.</summary>
/// <summary>
/// Represents the TenantFeatureDefinitionListResponse type.
/// </summary>
public sealed record TenantFeatureDefinitionListResponse(
    string Id,
    string Key,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string ValueType,
    string DefaultValue,
    string? Category,
    int SortOrder,
    bool IsActive,
    int PlanUsageCount,
    DateTime CreatedAt
);

/// <summary>Request body for creating a new feature definition.</summary>
/// <summary>
/// Represents the CreateTenantFeatureDefinitionRequest type.
/// </summary>
public sealed record CreateTenantFeatureDefinitionRequest(
    string Key,
    string? DisplayNameEn = null,
    string? DisplayNameAr = null,
    string ValueType = "Boolean",
    string DefaultValue = "false",
    string? Category = null,
    string? Description = null,
    int SortOrder = 0
);

/// <summary>Request body for updating an existing feature definition.</summary>
/// <summary>
/// Represents the UpdateTenantFeatureDefinitionRequest type.
/// </summary>
public sealed record UpdateTenantFeatureDefinitionRequest(
    string Key,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string ValueType,
    string DefaultValue,
    string? Category,
    string? Description,
    int SortOrder,
    bool IsActive
)
{ public byte[]? RowVersion { get; set; } }

// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
// GROUPED RESPONSE DTOs
// â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

/// <summary>
/// A category bucket within a tenant feature definition module group.
/// Backend-pre-grouped â€” no client-side useMemo/reduce needed.
/// </summary>
public sealed record TenantFeatureDefinitionCategoryGroup(
    string Category,
    IReadOnlyList<TenantFeatureDefinitionListResponse> Definitions
);

/// <summary>
/// Response DTO for tenant feature definitions grouped by Category.
/// Returned by GET /tenant-feature-definitions/grouped.
/// Single-level grouping (by Category) â€” TenantFeatureDefinitions don't have a module layer.
/// </summary>
public sealed record TenantFeatureDefinitionCategoryGroupResponse(
    string Category,
    IReadOnlyList<TenantFeatureDefinitionListResponse> Definitions
);

