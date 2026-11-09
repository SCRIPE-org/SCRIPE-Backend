using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 2 Step 2.1 Task 9: the ONE registry-driven answer to "does this
/// CustomFieldValueType own an Options string" -- replaces the hardcoded
/// `type == CustomFieldValueType.Select` comparison this module carried
/// independently at 7 separate sites (pre-plan analysis doc §3):
/// FieldDefinitionBundleBuilder.Build's own BuildOptions gate,
/// UpdateCustomFieldCommandHandler's twin-reconcile BuildOptions gate,
/// RepairFieldDefinitionTwinsCommandHandler's own BuildOptions gate (left
/// untouched by Task 9 -- out of its file scope, see task-9-report.md; closed
/// by Task 10, which also absorbed it as a carried-forward review item),
/// the two read-side ParseOptions-for-display gates
/// (GetEntityCustomFieldValuesQueryHandler.BuildResponse,
/// GetBulkEntityCustomFieldValuesQueryHandler.ToColumn), and the "Select
/// must carry Options, every other type must not" validation duplicated
/// between CreateCustomFieldCommandHandler.ValidateOptions and
/// UpdateCustomFieldCommandHandler's own former inline copy of the same two
/// checks. Task 10 also rewired BackfillEntityFieldValuesCommandHandler's own
/// Select-vs-other branch and ReconcileEntityFieldValuesQueryHandler's isSelect
/// determination onto this same helper (D34), and (L1, carried forward from
/// Task 9's review) the SEPARATE options-PERSISTENCE decision in both
/// CreateCustomFieldCommandHandler and UpdateCustomFieldCommandHandler
/// (previously its own independent `== CustomFieldValueType.Select` next to
/// the validation gate above -- equivalent today, but a data-loss shape for a
/// future non-boolean options-owning type if the two ever silently diverged).
///
/// The pre-plan analysis flagged the Create/Update pair above as a
/// "confirmed, already-live drift" between a hardened-for-localization
/// Create and a never-updated-to-match Update. Re-verified against the
/// REAL current source before this task changed anything (both files read
/// byte-for-byte, same ErrorCodes, same localization keys, same
/// conditions): no behavioral difference exists between them today -- see
/// task-9-report.md for the full comparison. Both handlers now share
/// ValidateOptionsOwnership below regardless, closing the FUTURE drift risk
/// a second hand-copy of the same rule always carries, and a pinning test
/// (CustomFieldOptionsOwnershipDriftTests) proves both reject the same
/// invalid input identically going forward.
///
/// Goes through IValueTypeHandlerRegistry.TryGet, not a bare enum
/// comparison against CustomField.ValueType -- so a future options-bearing
/// type (e.g. Wave 3.1's MultiSelect) needs NO edit to this file at all.
/// Wave 3.1 Task 4 (ruling R9.5, pre-plan analysis §1.3/R9) replaced the
/// original `handler is SelectValueTypeHandler` concrete-class identity
/// test below with a CAPABILITY signal -- `handler.Descriptor.HasOptions`
/// -- because the identity test rejected every options-owning type except
/// Select by construction: with MultiSelect's enum member and handler added
/// (Task 8) but this file unchanged, ValidateOptionsOwnership below would
/// have rejected every MultiSelect definition at creation with
/// "customFields.optionsNotAllowed", before MultiSelect's own handler ever
/// ran. Under the capability signal, a future options-owning type only has
/// to declare `HasOptions: true` on its own ValueTypeDescriptor -- the same
/// place every handler already declares its presentation metadata -- and is
/// recognized here automatically, instead of every call site (or this one)
/// needing its own copy re-discovered and re-duplicated the way this task's
/// own predecessor duplication was.
/// </summary>
public static class SelectOptionsOwnership
{
    /// <summary>
    /// True for any value type whose handler declares
    /// <see cref="ValueTypeDescriptor.HasOptions"/> -- a CAPABILITY signal,
    /// not a concrete-class identity test (Wave 3.1 Task 4, ruling R9.5).
    /// Trivially Select today (D30: the legality gate reads the legacy
    /// CustomField.Options shape, not FieldOption/FieldVersion.ConfigJson),
    /// and will extend to MultiSelect the moment Task 8 registers its
    /// handler with `HasOptions: true` -- no edit required in this file.
    /// This method now DERIVES its answer from ValueTypeDescriptor.HasOptions
    /// rather than maintaining a separate fact that happens to agree with
    /// it -- ValueTypeDescriptor.HasOptions is the single source of truth
    /// for options-ownership, and this method is just that same fact read
    /// through the registry for persistence-side callers. There is
    /// therefore nothing left for a test to compare this method against;
    /// see ValueTypeDescriptor.HasOptions's own doc comment, and
    /// ValueTypeHandlerDescriptorTests.
    /// Descriptor_HasOptions_ShouldMatchTheRecordedExpectation_ForEveryEnumMember,
    /// which is the real check -- a hand-authored expectation table, the
    /// same shape as that file's HasPlaceholder check, since HasOptions no
    /// longer has an independent backend signal to verify itself against.
    /// Returns false (never throws) for a type with no registered handler at
    /// all -- same "degrade gracefully, don't 500" posture Task 7/8 already
    /// established for TryGet call sites in this module.
    /// </summary>
    public static bool OwnsOptions(
        this IValueTypeHandlerRegistry registry,
        CustomFieldValueType type
    ) => registry.TryGet(type, out var handler) && handler?.Descriptor.HasOptions == true;

    /// <summary>
    /// The ONE shared "Select must carry Options, every other type must not"
    /// check -- both CreateCustomFieldCommandHandler and
    /// UpdateCustomFieldCommandHandler call this instead of keeping their own
    /// copy of the same two conditions. Returns null when the submission is
    /// valid, a validation Error otherwise; callers convert via Result's (and
    /// Result&lt;T&gt;'s) implicit operator from Error.
    /// </summary>
    public static Error? ValidateOptionsOwnership(
        this IValueTypeHandlerRegistry registry,
        CustomFieldValueType valueType,
        string? options,
        ILocalizer l
    )
    {
        var requiresOptions = registry.OwnsOptions(valueType);
        var hasOptions = !string.IsNullOrWhiteSpace(options);

        if (requiresOptions && !hasOptions)
        {
            return Error.Validation(ErrorCodes.Required, l["customFields.optionsRequired"]);
        }

        if (!requiresOptions && hasOptions)
        {
            return Error.Validation(ErrorCodes.InvalidFormat, l["customFields.optionsNotAllowed"]);
        }

        return null;
    }
}
