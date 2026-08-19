using System.ComponentModel.DataAnnotations;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Request DTO for creating a custom-field definition.
/// </summary>
public sealed record CreateCustomFieldRequest(
    [Required][MaxLength(100)] string EntityTypeKey,
    [Required][MaxLength(100)][RegularExpression("^[a-z][a-z0-9_]*$")] string Key,
    [Required][MaxLength(200)] string LabelEn,
    [MaxLength(200)] string? LabelAr,
    [MaxLength(200)] string? PlaceholderEn,
    [MaxLength(200)] string? PlaceholderAr,
    CustomFieldValueType ValueType,
    bool IsRequired,
    [MaxLength(4000)] string? Options,
    int SortOrder,
    bool IsGlobal = false,
    // Wave 2 Step 2.5: which closed validator (if any) this Text field's
    // values are checked against. Appended at the tail with a default so
    // every pre-existing positional call site keeps compiling unchanged
    // (same convention IsGlobal established above).
    ValidatorKind? ValidatorKind = null,
    [MaxLength(4000)] string? ValidatorParam = null,
    // Wave 5 row 5.2: optional group assignment, encrypted FieldGroup id.
    string? FieldGroupId = null,
    /// <summary>
    /// Arabic labels for the same options, newline-separated and positionally aligned with
    /// <c>Options</c>. Optional and may be shorter — an untranslated option falls back to English.
    /// </summary>
    [MaxLength(4000)] string? OptionsAr = null
);
