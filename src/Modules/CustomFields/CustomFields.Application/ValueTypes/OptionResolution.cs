using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 3.1 Task 8 (ruling R9.2). The FieldOption label-match logic Select's single
/// <c>ValueOptionId</c> resolution and MultiSelect's child-row resolution both
/// need -- extracted from SaveEntityCustomFieldValuesCommandHandler's own
/// dual-write option-write seam (previously
/// <c>candidateOptions.Where(...).OrderBy(...).FirstOrDefault(...)</c> inline in
/// that handler) into ONE shared place, instead of MultiSelect growing a second
/// hand-copy of the exact match rule the way the pre-plan analysis already
/// records this rule as duplicated between SaveEntityCustomFieldValuesCommandHandler
/// and BackfillEntityFieldValuesCommandHandler for Select alone (R9's own
/// reasoning section: "two independent code paths that happen to agree today (a
/// future drift risk)").
///
/// Deliberately NOT part of IValueTypeHandler (R9.2/R9.5): <c>Write</c> only
/// knows the 7 shared scalar columns, never EntityFieldValue's option-specific
/// <c>ValueOptionId</c> column or the EntityFieldValueOption child table -- this
/// helper is called FROM the write path (the command handler's own option-write
/// seam), not from a handler's own Write.
/// </summary>
public static class OptionResolution
{
    /// <summary>
    /// Resolves ONE label (Select) to its FieldOption id. Active options only,
    /// ordered by SortOrder before the first match -- a duplicate LabelEn across
    /// two options of the same version (legal: FieldOption.Key is positional, not
    /// label-derived) resolves deterministically (lowest SortOrder / display
    /// order wins) instead of depending on the candidate set's incoming
    /// enumeration order -- same tie-break both pre-existing call sites already
    /// used. Returns null (never throws) when no Active option matches -- D12's
    /// own "ValueText is written either way" contract depends on this being a
    /// silent miss, not a failure.
    /// </summary>
    public static Guid? ResolveSingle(IReadOnlyList<FieldOption> candidateOptions, string? label)
    {
        if (label is null)
        {
            return null;
        }

        return candidateOptions
            .Where(o => o.Status == FieldOptionStatus.Active)
            .OrderBy(o => o.SortOrder)
            .FirstOrDefault(o => string.Equals(o.LabelEn, label, StringComparison.Ordinal))
            ?.Id;
    }

    /// <summary>
    /// Resolves an ORDERED list of labels (MultiSelect) to their FieldOption ids,
    /// preserving the CALLER's own order -- selection order (R1's child-table
    /// <c>SortOrder</c> column is "the order the user selected in"), a genuinely
    /// different order than <c>FieldOption.SortOrder</c> (the admin-authored
    /// display order, used only for read-side rendering -- out of this backend
    /// helper's scope). Each label is matched independently via
    /// <see cref="ResolveSingle"/>'s own tie-break rule, so a duplicate LabelEn
    /// resolves the same way here as it does for Select.
    ///
    /// A label with no Active match is silently OMITTED from the result, not
    /// thrown -- MultiSelectValueTypeHandler.Validate has already rejected any
    /// label outside <c>definition.Options</c> before this ever runs, so a miss
    /// here can only mean a FieldOption was deactivated in the narrow window
    /// between validation and this resolution (the same TOCTOU window Select's
    /// own single-id resolution has always had, via <see cref="ResolveSingle"/>
    /// above returning null in that same race).
    /// </summary>
    public static IReadOnlyList<(Guid FieldOptionId, string Label)> ResolveMany(
        IReadOnlyList<FieldOption> candidateOptions,
        IReadOnlyList<string> labels
    )
    {
        var results = new List<(Guid, string)>(labels.Count);
        foreach (var label in labels)
        {
            var id = ResolveSingle(candidateOptions, label);
            if (id is { } resolvedId)
            {
                results.Add((resolvedId, label));
            }
        }

        return results;
    }
}
