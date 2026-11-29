using System.ComponentModel.DataAnnotations;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.DTOs;

/// <summary>
/// Request DTO for updating a custom-field definition.
/// EntityTypeKey and Key are immutable and therefore not accepted here.
/// Deliberately carries no ValueType either -- Update's validator gate reads
/// the persisted entity's ValueType, never a client-supplied one (Wave 2
/// Step 2.5 Task 2).
/// </summary>
public sealed record UpdateCustomFieldRequest(
    [Required] [MaxLength(200)] string LabelEn,
    [MaxLength(200)] string? LabelAr,
    [MaxLength(200)] string? PlaceholderEn,
    [MaxLength(200)] string? PlaceholderAr,
    bool IsRequired,
    [MaxLength(4000)] string? Options,
    int SortOrder,
    bool? IsActive,
    // Wave 2 Step 2.5: appended at the tail with a default so every
    // pre-existing positional call site keeps compiling unchanged.
    ValidatorKind? ValidatorKind = null,
    [MaxLength(4000)] string? ValidatorParam = null,
    // Wave 5 row 5.2: optional group re-assignment, encrypted FieldGroup id.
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
    bool? IsGlobal = null,
    byte[]? RowVersion = null
);
