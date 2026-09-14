namespace CustomFields.Application.DTOs;

/// <summary>
/// Response DTO for a field group (Wave 5 row 5.2).
/// </summary>
public sealed record FieldGroupResponse(
    string Id,
    string EntityTypeKey,
    /// <summary>
    /// The group's portable machine key (Wave 6 row 6.5). Returned because it is what a schema export
    /// carries and what a re-import matches on — a client that cannot read it back cannot show an
    /// admin which group an exported definition refers to.
    /// </summary>
    string StableKey,
    string LabelEn,
    string? LabelAr,
    int SortOrder,
    // True for a platform-owned (TenantId == null) group inherited by every tenant --
    // same convention as CustomFieldListResponse.IsGlobal.
    bool IsGlobal
);
