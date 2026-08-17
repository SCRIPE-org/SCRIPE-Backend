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
/// type (e.g. Wave 3.1's MultiSelect) only has to extend the type-check in
/// OwnsOptions below, in this ONE place, instead of every call site across
/// the module needing its own copy re-discovered and re-duplicated the way
/// this task's own predecessor duplication was.
/// </summary>
public static class SelectOptionsOwnership
{
    /// <summary>
    /// True only for the value type(s) whose handler owns an Options string --
    /// trivially Select today (D30: the legality gate reads the legacy
    /// CustomField.Options shape, not FieldOption/FieldVersion.ConfigJson).
    /// Returns false (never throws) for a type with no registered handler at
    /// all -- same "degrade gracefully, don't 500" posture Task 7/8 already
    /// established for TryGet call sites in this module.
    /// </summary>
    public static bool OwnsOptions(this IValueTypeHandlerRegistry registry, CustomFieldValueType type) =>
        registry.TryGet(type, out var handler) && handler is SelectValueTypeHandler;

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
        ILocalizer l)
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
