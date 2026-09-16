using CustomFields.Domain.Enums;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Response DTO for a custom-field definition in list results (GET list).
/// </summary>
public sealed record CustomFieldListResponse(
    string Id,
    string EntityTypeKey,
    string Key,
    string LabelEn,
    string? LabelAr,
    CustomFieldValueType ValueType,
    bool IsRequired,
    int SortOrder,
    bool IsActive,
    DateTime CreatedAt,
    // True only for a platform-owned definition explicitly inherited by every tenant.
    bool IsGlobal,
    CustomFieldScope Scope = CustomFieldScope.Tenant,
    bool IsInherited = false,
    bool CanManage = false
);
