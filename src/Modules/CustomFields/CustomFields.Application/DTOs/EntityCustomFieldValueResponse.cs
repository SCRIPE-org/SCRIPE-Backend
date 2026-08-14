using CustomFields.Domain.Enums;

namespace CustomFields.Application.DTOs;

/// <summary>
/// One entity type's custom-field definition merged with its stored value (if any)
/// for a specific owner record, or with Value = null when listing definitions for
/// a not-yet-created record (the create-form shape). Value's runtime JSON type
/// follows ValueType: string (Text/Select), number (Number), boolean (Boolean),
/// ISO-8601 UTC string (Date), or null.
/// </summary>
public sealed record EntityCustomFieldValueResponse(
    string CustomFieldId,
    string Key,
    string LabelEn,
    string? LabelAr,
    string? PlaceholderEn,
    string? PlaceholderAr,
    CustomFieldValueType ValueType,
    bool IsRequired,
    string[]? Options,
    int SortOrder,
    object? Value
);
