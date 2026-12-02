using System.ComponentModel.DataAnnotations;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Request DTO for creating a custom-field definition.
/// </summary>
public sealed record CreateCustomFieldRequest(
    [Required] [MaxLength(100)] string EntityTypeKey,
    [Required]
    [MaxLength(100)]
    [RegularExpression(
        "^[a-z][a-z0-9_]*$",
        ErrorMessage = "Key must start with a lowercase letter and contain only lowercase letters, numbers, and underscores (e.g. 'national_id')."
    )]
        string Key,
    [Required] [MaxLength(200)] string LabelEn,
    [MaxLength(200)] string? LabelAr,
    [MaxLength(200)] string? PlaceholderEn,
    [MaxLength(200)] string? PlaceholderAr,
    CustomFieldValueType ValueType,
    bool IsRequired,
    [MaxLength(4000)] string? Options,
    int SortOrder,
    bool? IsGlobal = null,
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
    [MaxLength(4000)] string? OptionsAr = null,
    /// <summary>
    /// Data classification for this field's values (Wave 6 ruling R10).
    ///
    /// <para>
    /// A curation and disclosure-control label, NOT the access-control mechanism -- field-level
    /// security is what decides who may read a value. See <c>CustomField.Sensitivity</c>.
    /// </para>
    /// </summary>
    FieldSensitivity Sensitivity = FieldSensitivity.None,
    /// <summary>
    /// Whether this field appears in exports (capability C08). Defaults to <b>true</b>: the twin
    /// landing column was hardcoded false, which meant an exporter honouring it would have exported
    /// zero columns.
    ///
    /// <para>
    /// Not a security boundary. Turning it off is curation, not authorization -- what keeps a value
    /// out of an export the caller may not see is field-level security and the tenant scope, applied
    /// independently of this flag.
    /// </para>
    /// </summary>
    bool IsExportable = true,
    /// <summary>
    /// Which entity type a reference field is PINNED to, e.g. <c>"hrms.staff-member"</c> — validated
    /// against <c>IEntityTypeRegistry</c> and against the value type's own code-owned target allowlist,
    /// and persisted in the registry's canonical casing.
    ///
    /// <para>
    /// Only legal on a value type that targets another entity type (EntityReference, UserReference);
    /// sending one for any other type is refused rather than ignored. Null/omitted leaves the field
    /// UNPINNED, which stays legal forever: a client then names the target type with each value, exactly
    /// as every reference field created before this existed does. See
    /// <c>CustomField.ReferenceTargetEntityTypeKey</c>.
    /// </para>
    /// </summary>
    [MaxLength(100)] string? ReferenceTargetEntityTypeKey = null,
    CustomFieldScope? Scope = null,
    /// <summary>
    /// Optional encrypted published OptionSetVersionId to bind this field to immediately upon creation.
    /// When provided for a Select or MultiSelect field, options are automatically derived and bound
    /// from the specified option set.
    /// </summary>
    string? OptionSetVersionId = null
);
