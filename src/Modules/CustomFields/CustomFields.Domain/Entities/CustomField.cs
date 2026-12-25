using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Entities;

/// <summary>
/// A tenant-configurable custom field definition. Tenant-scoped when `TenantId`
/// is set. `TenantId == null` is a PLATFORM-OWNED row whose visibility depends on
/// <see cref="IsGloballyAvailable"/>: true = Global (inherited by every tenant),
/// false = PlatformOnly (visible in platform context only). Attached
/// to a host entity by its stable entity-type key (from the cross-module
/// Entity-Type Registry, 2A-08) rather than an FK, so CustomFields never couples
/// to another module's schema. Values are stored per-instance and typed (no
/// MetadataJson).
/// </summary>
public class CustomField : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// <para>
    /// For a platform-owned definition (TenantId is null): true means Global —
    /// inherited by every tenant; false means PlatformOnly — visible in platform
    /// context only. Tenant-owned definitions are ALWAYS tenant-only.
    /// </para>
    /// <para>
    /// That invariant is enforced at every persistence layer: the CLR default here,
    /// the database column default, and the per-provider check constraint
    /// (<c>CK_CustomFields_TenantScope</c>/<c>CK_custom_fields_tenant_scope</c>/
    /// <c>CK_CUSTOM_FIELDS_TENANT_SCOPE</c>) which rejects any tenant-owned row
    /// carrying this flag. The default is deliberately FALSE (fail-closed): a
    /// definition is never globally available unless explicitly published as Global.
    /// </para>
    /// </summary>
    public bool IsGloballyAvailable { get; set; } = false;

    /// <summary>Stable entity-type key this field extends, e.g. "contacts.person" (validated against IEntityTypeRegistry).</summary>
    public string EntityTypeKey { get; set; } = null!;

    /// <summary>Machine key, unique per (tenant, entity type), e.g. "shirt_size".</summary>
    public string Key { get; set; } = null!;

    public string LabelEn { get; set; } = null!;
    public string? LabelAr { get; set; }

    /// <summary>Placeholder text shown inside the empty input on every form this
    /// field renders on (Text/Number/Select fields only — Boolean/Date inputs
    /// have no placeholder concept). Optional; a field with none renders with
    /// no placeholder, same as before this existed.</summary>
    public string? PlaceholderEn { get; set; }
    public string? PlaceholderAr { get; set; }

    public CustomFieldValueType ValueType { get; set; }
    public bool IsRequired { get; set; }

    /// <summary>Allowed options for Select fields, stored as a newline-separated list (null otherwise).</summary>
    public string? Options { get; set; }

    /// <summary>
    /// Arabic labels for the same options, newline-separated and POSITIONALLY ALIGNED with
    /// <see cref="Options"/> -- entry N here is the Arabic label for entry N there.
    ///
    /// WHY A PARALLEL COLUMN RATHER THAN RESHAPING Options
    /// ---------------------------------------------------
    /// Options is a live production column read by five call sites and by the write-side validator,
    /// and its exact text is the contract a client round-trips (see CustomFieldOptionsParser's own
    /// doc comment: the read and write paths must derive the identical list or a client can be
    /// rejected for submitting what GET returned). Reshaping it into JSON would rewrite every stored
    /// row and every parser at once. A parallel nullable column is additive: existing rows have null
    /// here and behave exactly as before.
    ///
    /// POSITIONAL, matching how FieldOption already keys options (`opt-1`, `opt-2`, ... assigned by
    /// position in FieldDefinitionBundleBuilder.BuildOptions) -- so this introduces no new alignment
    /// concept, it reuses the one the module already relies on.
    ///
    /// A SHORTER OR ABSENT LIST IS LEGAL. An option with no Arabic label falls back to its English
    /// one at render time, so a tenant can translate some options and not others, and a field created
    /// before this column existed keeps working untouched.
    /// </summary>
    public string? OptionsAr { get; set; }

    /// <summary>
    /// Which entity type an <see cref="CustomFieldValueType.EntityReference"/> /
    /// <see cref="CustomFieldValueType.UserReference"/> field is PINNED to — "this field holds an
    /// Employee", not "this field holds a reference to something". Null on every other value type,
    /// and null on a reference field that is deliberately left unpinned.
    ///
    /// <para>
    /// WHY THIS IS A COLUMN HERE AND NOT <c>FieldVersion.ConfigJson</c>, which is the slot that looks
    /// purpose-built for it. Three findings, each verified against the source rather than assumed:
    /// </para>
    ///
    /// <list type="number">
    ///   <item>NEITHER CONSUMER CAN REACH IT. <c>IValueTypeHandler.Validate</c>
    ///         receives a <see cref="CustomField"/> — that is the definition shape the whole value
    ///         write path is built on — and both values-read handlers
    ///         (<c>GetEntityCustomFieldValuesQueryHandler</c>,
    ///         <c>GetBulkEntityCustomFieldValuesQueryHandler</c>) load <see cref="CustomField"/> and
    ///         never load a <c>FieldVersion</c> at all. A ConfigJson home would mean a new
    ///         per-request twin query on the read side and either an interface change across all
    ///         nineteen handlers or a second definition shape threaded through the save loop.</item>
    ///   <item>NOTHING READS <c>ConfigJson</c>. It is written in exactly one place (a draft copying
    ///         its source version) and read nowhere, so mirroring into it would add a write path with
    ///         no reader — precisely the inert-column shape ruling R10 catalogued four of and
    ///         refused to grow a fifth.</item>
    ///   <item>THE SCHEMA EXPORT WOULD DROP IT. <c>SchemaBundle</c> is assembled from
    ///         <see cref="CustomField"/> plus the <c>FieldDefinition</c> twin and reads no
    ///         <c>FieldVersion</c>, so a ConfigJson-only constraint would vanish on export and come
    ///         back unpinned on import — the "loss only surfaces on re-import" failure that bundle's
    ///         own doc comment exists to warn about.</item>
    /// </list>
    ///
    /// <para>
    /// So this follows the precedent set by <c>ValidatorKind</c>/<c>ValidatorParam</c>
    /// (ruling D1) exactly: a narrow nullable column on the still-live CustomField table, holding
    /// per-definition configuration that a value-type handler consumes at validation time, gated by
    /// one shared ownership helper (<c>ReferenceTargetOwnership</c>, sibling to
    /// <c>SelectOptionsOwnership</c> and <c>ValidatorKindOwnership</c>). Like those two it is
    /// unmirrored onto FieldDefinition/FieldVersion, and must be carried forward explicitly if
    /// Step 1.5 Part B ever drops these columns from CustomField.
    /// </para>
    ///
    /// <para>
    /// NULLABLE, AND NULL MEANS "UNPINNED" — never "not configured yet, reject everything". Every
    /// reference field that exists today was created before this column did, so a required pin would
    /// make each one unsavable until re-pinned, and a Validate that refused on null would break every
    /// stored reference on its next write. Null therefore reproduces the pre-column behaviour exactly:
    /// the client names the target type per value, and the handler's own code-owned allowlist is the
    /// only policy applied. Same "clearing (or never setting) is always legal" ruling
    /// <c>ValidatorKind</c> already made for itself.
    /// </para>
    ///
    /// <para>
    /// THE PIN CONSTRAINS WRITES; IT DOES NOT REWRITE READS. A stored value keeps its OWN
    /// <c>ValueTargetEntityTypeKey</c>, so re-pointing this column leaves historical values
    /// interpretable as what they actually pointed at — the same invariant
    /// <c>EntityFieldValue.FieldVersionId</c> exists for. See
    /// <c>EntityReferenceValueTypeHandler.Validate</c>.
    /// </para>
    /// </summary>
    public string? ReferenceTargetEntityTypeKey { get; set; }

    /// <summary>Which closed validator (if any) a Text field's values are checked against
    /// (Wave 2 Step 2.5, ruling D1). Deliberately NOT mirrored onto FieldDefinition/FieldVersion
    /// -- D1 forbids FieldVersion.ConfigJson (that would pull deferred Wave 3 config-schema work
    /// forward out of sequence), and FieldVersion has no validator-shaped member today. This is
    /// the module's first unmirrored CustomField column pair; it must be carried forward
    /// explicitly if/when Step 1.5 Part B drops these columns from CustomField.</summary>
    public ValidatorKind? ValidatorKind { get; set; }

    /// <summary>Per-kind parameter for the 6 parameterized ValidatorKind members (null for the
    /// 7 fixed-format ones and whenever ValidatorKind is null). Same unmirrored-column caveat
    /// as ValidatorKind above.</summary>
    public string? ValidatorParam { get; set; }

    public int SortOrder { get; set; }

    /// <summary>
    /// Data classification for this field's values (Wave 6 row 6.3/6.4, ruling R10).
    ///
    /// <para>
    /// A CURATION AND DISCLOSURE-CONTROL label, not the access-control mechanism. Field-level
    /// security -- the per-role/group restricted-field set resolved by
    /// <c>ICustomFieldRestrictionResolver</c> -- is what actually decides who may read a value.
    /// Sensitivity says how the value should be TREATED once someone may read it: whether an export
    /// marks it, whether a bulk download is expected to carry it.
    /// </para>
    ///
    /// <para>
    /// The twin column on <c>FieldDefinition</c> shipped in Wave 1 as a landing column and was
    /// hardcoded to <c>None</c> by the bundle builder, settable through no DTO. This is the source
    /// column that finally makes it writable.
    /// </para>
    /// </summary>
    public FieldSensitivity Sensitivity { get; set; } = FieldSensitivity.None;

    /// <summary>
    /// Whether this field appears in exports (design spec capability C08; Wave 6 ruling R10).
    ///
    /// <para>
    /// <b>Defaults to true, and that default is deliberate.</b> The twin landing column on
    /// <c>FieldDefinition</c> was hardcoded <c>false</c>, which meant an exporter honouring it would
    /// have exported ZERO columns -- the defect ruling R10 identified. Defaulting to false here would
    /// reproduce it exactly, and would make an admin tick a box per field before an export produced
    /// anything.
    /// </para>
    ///
    /// <para>
    /// <b>This is not a security boundary and must never be used as one.</b> Turning it off is
    /// curation -- "this field is noise in a spreadsheet" -- not authorization. What keeps a value out
    /// of an export the caller may not see is field-level security and the tenant scope, both applied
    /// independently of this flag. An implementer who treats a false here as "protected" has
    /// misplaced the control.
    /// </para>
    /// </summary>
    public bool IsExportable { get; set; } = true;

    // IsActive is inherited from Entity<Guid> (defaults to true); do not redeclare (would shadow the base).
}
