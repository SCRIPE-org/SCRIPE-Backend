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
    DateTime? ModifiedAt
);
