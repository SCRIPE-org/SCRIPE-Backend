namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Presentation metadata for one CustomFieldValueType. This is the member
/// Step 2.1's own pre-plan analysis (Â§6) instructed be defined on
/// IValueTypeHandler -- so Step 2.2's frontend catalog wouldn't be blocked
/// later -- but which was silently dropped when Step 2.1's implementation
/// plan transcribed the interface's member list; caught only by Step 2.1's
/// final whole-branch review (see the ledger's Wave 2 Step 2.1 section) and
/// deliberately NOT retrofitted then, because its shape was still genuinely
/// unknown at that point. Step 2.2 is Descriptor's real first consumer, so
/// this is where the shape actually gets decided.
///
/// The shape below is a field-for-field mirror of SCRIPE-Frontend's own
/// ValueTypeCatalogEntry (custom-field/src/presentation/valueTypeRegistry.ts,
/// shipped in this same Step 2.2's Task 1, commit 81883d2e) -- that frontend
/// catalog is Descriptor's one concrete, already-built consumer, so this
/// type is grounded in what it actually needs rather than invented in the
/// abstract. A speculative "icon"/"group" shape (the placeholder language
/// Step 2.1's pre-plan analysis used before any real consumer existed) has
/// zero evidence behind it and is deliberately NOT included here.
///
/// The backend has never carried this concept before now -- Resources/en.json
/// and ar.json (CustomFields.Application) have no customField.valueTypes.*
/// (or equivalent) keys, and no other backend source defines per-value-type
/// presentation metadata. LabelKey below reuses the frontend's own existing
/// i18n key strings (custom-field.en.ts/custom-field.ar.ts,
/// customField.valueTypes.* namespace) verbatim rather than inventing new
/// ones, since those are the real, already-established label identifiers --
/// the backend does not localize this string itself, it only names the key
/// the frontend already resolves.
/// </summary>
/// <param name="LabelKey">
/// i18n key for this type's display label, under the frontend's
/// customField.valueTypes.* namespace (already established there;
/// mirrored verbatim, not backend-localized).
/// </param>
/// <param name="BadgeVariant">
/// Badge tone shown in admin/read-only contexts. Mirrors
/// ValueTypeBadgeVariant's value union exactly ("default" | "secondary" |
/// "info" | "success" | "warning") -- kept as a plain string here rather
/// than a backend enum, since the set of legal values is owned by the
/// frontend's badge component, not by this module.
/// </param>
/// <param name="HasPlaceholder">
/// Whether this type has a placeholder concept (false for Boolean/Date,
/// mirrors NO_PLACEHOLDER_VALUE_TYPES inverted).
/// </param>
/// <param name="HasOptions">
/// Whether this type owns an Options list (true only for Select today).
/// This field IS the single source of truth for options-ownership:
/// SelectOptionsOwnership.OwnsOptions (the backend validation/write-side
/// signal) derives its answer directly from this value
/// (`handler?.Descriptor.HasOptions == true`) rather than maintaining a
/// separate fact of its own (Wave 3.1 Task 4, ruling R9.5 -- it previously
/// used a `handler is SelectValueTypeHandler` concrete-class identity check
/// instead, a genuinely independent signal that Task 4 correctly replaced
/// because it rejected every options-owning type except Select by
/// construction). Because OwnsOptions is now defined in terms of this
/// field, there is no independent backend signal left to check this value
/// against -- ValueTypeHandlerDescriptorTests' ExpectedHasOptions table is
/// deliberately hand-authored ground truth for that reason, the same
/// position HasPlaceholder is already in.
/// </param>
/// <param name="FieldConfigType">
/// The frontend FieldConfig["type"] this value type maps to for editing
/// (e.g. "text", "number", "switch", "date", "select") -- mirrors
/// VALUE_TYPE_TO_FIELD_TYPE's existing values verbatim.
/// </param>
/// <summary>
/// Represents the ValueTypeDescriptor type.
/// </summary>
public sealed record ValueTypeDescriptor(
    string LabelKey,
    string BadgeVariant,
    bool HasPlaceholder,
    bool HasOptions,
    string FieldConfigType
);
