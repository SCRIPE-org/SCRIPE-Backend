using CustomFields.Domain.Enums;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Response DTO for a custom-field definition (GET by ID).
/// </summary>
public sealed record CustomFieldResponse(
    string Id,
    string EntityTypeKey,
    string Key,
    string LabelEn,
    string? LabelAr,
    string? PlaceholderEn,
    string? PlaceholderAr,
    CustomFieldValueType ValueType,
    bool IsRequired,
    string? Options,
    int SortOrder,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    // Wave 2 Step 2.5: appended at the tail with a default so every
    // pre-existing positional call site keeps compiling unchanged. Not
    // carried on CustomFieldListResponse (R3) -- that response is
    // deliberately form-population-free.
    ValidatorKind? ValidatorKind = null,
    string? ValidatorParam = null
);
