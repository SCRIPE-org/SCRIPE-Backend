namespace Entitlements.Application.DTOs;

// ──────────────────────────────────────────────────────────────────
// TENANT FEATURE DEFINITION DTOs
// ──────────────────────────────────────────────────────────────────

/// <summary>Full detail response for a tenant feature definition.</summary>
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
);
