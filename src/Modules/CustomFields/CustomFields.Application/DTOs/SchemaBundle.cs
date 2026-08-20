using CustomFields.Domain.Enums;

namespace CustomFields.Application.DTOs;

/// <summary>
/// A portable custom-field schema — Wave 6 row 6.5.
///
/// EVERY IDENTIFIER HERE IS A NATURAL KEY. NO GUIDS, NO ENCRYPTED IDS.
/// -------------------------------------------------------------------
/// The point of this bundle is to move a schema between environments, and a <c>Guid</c> is
/// per-environment while an encrypted id is per-environment AND unstable (AES-GCM uses a fresh nonce
/// per call, so the same id encrypts differently every time). A bundle carrying either would import
/// as a pile of unrelated new rows.
///
/// So: a definition is identified by <c>(entityTypeKey, key)</c> — the unique triple
/// <c>FieldDefinitionConfiguration</c> already enforces, minus the tenant — and a group by
/// <c>(entityTypeKey, stableKey)</c>, which is why <c>FieldGroup.StableKey</c> had to be added before
/// this row could exist at all.
///
/// <b>Not <c>CorrelationId</c>, which looks like the cross-environment key and is not one.</b> It is a
/// request-trace id sharing <c>AuditService</c>'s source and is non-unique by construction.
///
/// A COMPLETE SCHEMA LIVES IN TWO TABLES AND NEITHER IS COMPLETE ALONE
/// ------------------------------------------------------------------
/// <c>ValidatorKind</c> and <c>ValidatorParam</c> exist only on <c>CustomField</c>; <c>FieldGroupId</c>
/// exists only on the <c>FieldDefinition</c> twin. An export that read one table would silently drop
/// either the validators or the grouping, and the loss would only surface on re-import.
///
/// WHAT IS DELIBERATELY ABSENT
/// ---------------------------
/// No values, no ids, no timestamps, no actor names, no tenant identifiers. A schema bundle describes
/// SHAPE. Including a tenant id would make the file tenant-specific — the opposite of portable — and
/// including timestamps would make two exports of the same schema differ, which defeats diffing.
/// </summary>
/// <param name="FormatVersion">
/// Bumped when the shape changes incompatibly. An importer that does not recognise the value must
/// REFUSE rather than guess: a bundle half-understood is worse than one rejected, because the half it
/// understood is already written.
/// </param>
/// <param name="EntityTypeKey">
/// Present when the export was scoped to a single entity type, null when it covers all of them.
/// Recorded so an importer can tell a partial bundle from a complete one and not treat absent entity
/// types as deletions.
/// </param>
/// <param name="Groups">Groups referenced by the definitions, plus any empty groups in scope.</param>
/// <param name="Definitions">The field definitions.</param>
public sealed record SchemaBundle(
    int FormatVersion,
    string? EntityTypeKey,
    IReadOnlyList<SchemaGroup> Groups,
    IReadOnlyList<SchemaDefinition> Definitions
)
{
    /// <summary>The only version this codebase writes, and the only one it will read.</summary>
    public const int CurrentFormatVersion = 1;
}

/// <summary>
/// A field group, identified by its natural key.
/// </summary>
public sealed record SchemaGroup(
    string EntityTypeKey,
    string StableKey,
    string LabelEn,
    string? LabelAr,
    int SortOrder,
    /// <summary>
    /// True for a platform-owned group. Carried so an import into a platform context can recreate the
    /// ownership, and so an import into a TENANT context can refuse rather than silently converting a
    /// platform group into a tenant-owned one.
    /// </summary>
    bool IsGlobal
);

/// <summary>
/// A field definition, identified by <c>(EntityTypeKey, Key)</c>.
/// </summary>
public sealed record SchemaDefinition(
    string EntityTypeKey,
    string Key,
    string LabelEn,
    string? LabelAr,
    string? PlaceholderEn,
    string? PlaceholderAr,
    CustomFieldValueType ValueType,
    bool IsRequired,
    bool IsActive,
    int SortOrder,
    /// <summary>Newline-separated, as stored. Positionally aligned with <see cref="OptionsAr"/>.</summary>
    string? Options,
    string? OptionsAr,
    ValidatorKind? ValidatorKind,
    string? ValidatorParam,
    FieldSensitivity Sensitivity,
    bool IsExportable,
    /// <summary>
    /// The group's <c>StableKey</c>, or null when ungrouped. A KEY, not an id — see
    /// <see cref="SchemaBundle"/>. An importer that meets an unknown group key may either create the
    /// group from this bundle's <c>Groups</c> list or leave the definition ungrouped, which is always
    /// legal (<c>FieldDefinition.FieldGroupId</c> is nullable with <c>OnDelete(SetNull)</c>).
    /// </summary>
    string? GroupStableKey,
    /// <summary>
    /// True for a platform-owned definition. Same reasoning as <see cref="SchemaGroup.IsGlobal"/>.
    /// </summary>
    bool IsGlobal
);
