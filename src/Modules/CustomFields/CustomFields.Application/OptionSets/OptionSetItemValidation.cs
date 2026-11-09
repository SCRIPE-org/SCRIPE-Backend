using Core.Application.Common;
using Core.Application.Localization;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Shape checks on a submitted item list, shared by the create-version and edit-draft paths.
///
/// <para>
/// Shared rather than duplicated because the two paths write to the same columns and the same unique
/// index -- a rule that held on create and not on edit would simply move the failure from a typed
/// refusal to a <c>DbUpdateException</c>. Contrast <c>OptionSetRefusals</c>, where only the message is
/// shared and every condition stays inline: these are validation rules, not per-path security guards.
/// </para>
/// </summary>
internal static class OptionSetItemValidation
{
    /// <summary>Matches <c>OptionSetItemConfiguration</c>'s Key column, which matches FieldOption's.</summary>
    public const int MaxKeyLength = 100;

    /// <summary>Matches <c>OptionSetItemConfiguration</c>'s LabelEn/LabelAr columns.</summary>
    public const int MaxLabelLength = 200;

    /// <summary>
    /// Returns the first problem with the list, or null when it is fit to store.
    /// </summary>
    public static Error? Validate(IReadOnlyList<OptionSetItemInput>? items, ILocalizer l)
    {
        if (items is null || items.Count == 0)
        {
            // A version with no items is not merely useless -- binding a field to one would deactivate
            // every set-owned option the field currently shows, which is a destructive act dressed up
            // as an empty edit.
            return Error.Validation(
                ErrorCodes.Required,
                l["customFields.optionSets.itemsRequired"]
            );
        }

        // Case-INSENSITIVE, matching OptionSetMaterialiser.FindLocalKeyCollisions. A version holding
        // both "u18" and "U18" would pass a case-sensitive check here and then collide against a
        // single local option at bind time, where the refusal is far harder to interpret.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in items)
        {
            var key = item.Key?.Trim() ?? string.Empty;

            if (key.Length == 0)
            {
                return Error.Validation(ErrorCodes.Required, l.Required("optionKey"));
            }

            if (key.Length > MaxKeyLength)
            {
                return Error.Validation(
                    ErrorCodes.MaxLength,
                    l["customFields.optionSets.itemKeyTooLong", new { key, max = MaxKeyLength }]
                );
            }

            if (string.IsNullOrWhiteSpace(item.LabelEn))
            {
                return Error.Validation(ErrorCodes.Required, l.Required("optionLabel"));
            }

            if (
                item.LabelEn.Length > MaxLabelLength
                || (item.LabelAr is not null && item.LabelAr.Length > MaxLabelLength)
            )
            {
                return Error.Validation(
                    ErrorCodes.MaxLength,
                    l["customFields.optionSets.itemLabelTooLong", new { key, max = MaxLabelLength }]
                );
            }

            if (!seen.Add(key))
            {
                // The (OptionSetVersionId, Key) unique index would refuse the write anyway; this turns
                // a DbUpdateException into an answer that names the offending key.
                return Error.Validation(
                    ErrorCodes.Unique,
                    l["customFields.optionSets.duplicateItemKey", new { key }]
                );
            }
        }

        return null;
    }
}
