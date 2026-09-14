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
    /// <summary>
    /// Arabic option labels, positionally aligned with <c>Options</c>. Returned for the same reason
    /// <c>Options</c> is: an edit form has to read back exactly what it wrote, or a round trip loses
    /// the translations.
    /// </summary>
    string? OptionsAr,
    int SortOrder,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    // Wave 2 Step 2.5: appended at the tail with a default so every
    // pre-existing positional call site keeps compiling unchanged. Not
    // carried on CustomFieldListResponse (R3) -- that response is
    // deliberately form-population-free.
    ValidatorKind? ValidatorKind = null,
    string? ValidatorParam = null,
    // Wave 5 row 5.2: encrypted FieldGroup id, null when ungrouped. Lives on
    // FieldDefinition, not CustomField (see UpdateCustomFieldCommandHandler's own
    // comment) -- GetCustomFieldByIdQueryHandler patches this in via a supplemental
    // twin lookup after the CustomFieldMappingRule mapping runs, since the mapping
    // rule itself only ever sees the CustomField entity. Deliberately required here:
    // UpdateCustomFieldCommand uses full-replace semantics for every field (same as
    // LabelAr/Options/ValidatorKind above), so an edit form MUST be able to read the
    // current group back to resubmit it unchanged -- without this, any edit made
    // through a form that doesn't yet manage groups would silently clear the
    // assignment. Not carried on CustomFieldListResponse, same "form-population-only"
    // precedent ValidatorKind/ValidatorParam already established there (R3).
    string? FieldGroupId = null,
    /// <summary>
    /// Data classification (Wave 6 ruling R10). Returned for the same full-replace reason
    /// <c>FieldGroupId</c> is: <c>UpdateCustomFieldCommand</c> replaces every property, so an edit
    /// form that cannot read the current value back would silently reset it to <c>None</c> on any
    /// unrelated save.
    /// </summary>
    FieldSensitivity Sensitivity = FieldSensitivity.None,
    /// <summary>
    /// Whether this field appears in exports (capability C08). Same full-replace reasoning as
    /// <c>Sensitivity</c> — and here the silent reset would be worse, because the default is
    /// <c>true</c>: a form that could not read this back would silently re-enable export on a field
    /// an admin had deliberately excluded.
    /// </summary>
    bool IsExportable = true,
    /// <summary>
    /// Which entity type this reference field is pinned to, or null when unpinned (and always null for
    /// a value type that targets nothing). Returned for the same full-replace reason
    /// <c>Sensitivity</c> and <c>FieldGroupId</c> are: <c>UpdateCustomFieldCommand</c> replaces every
    /// property, so an edit form that could not read the current pin back would silently UNPIN the
    /// field on any unrelated save — turning a deliberate "this field holds an Employee" into "this
    /// field holds anything" with no one having asked for it.
    /// </summary>
    string? ReferenceTargetEntityTypeKey = null,
    CustomFieldScope Scope = CustomFieldScope.Tenant,
    bool IsGlobal = false,
    bool IsInherited = false,
    bool CanManage = false
);
