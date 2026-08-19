namespace CustomFields.Application.DTOs;

/// <summary>
/// Response DTO for a field group (Wave 5 row 5.2).
/// </summary>
public sealed record FieldGroupResponse(
    string Id,
    string EntityTypeKey,
    string LabelEn,
    string? LabelAr,
    int SortOrder,
    // True for a platform-owned (TenantId == null) group inherited by every tenant --
    // same convention as CustomFieldListResponse.IsGlobal.
    bool IsGlobal
);
