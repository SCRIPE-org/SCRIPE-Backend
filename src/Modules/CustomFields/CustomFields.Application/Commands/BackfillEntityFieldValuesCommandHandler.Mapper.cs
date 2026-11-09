using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Commands;

/// <summary>
/// Partial implementation of <see cref="BackfillEntityFieldValuesCommandHandler"/> containing entity mapping logic.
/// </summary>
public sealed partial class BackfillEntityFieldValuesCommandHandler
{
    /// <summary>
    /// Maps a legacy custom field value record to a typed entity field value snapshot.
    /// </summary>
    /// <param name="source">The source legacy custom field value.</param>
    /// <param name="version">The active field version schema.</param>
    /// <param name="optionsByVersionId">Lookup dictionary of field options indexed by version ID.</param>
    /// <returns>A mapped <see cref="EntityFieldValue"/> entity ready for persistence.</returns>
    private EntityFieldValue MapSourceToEntityFieldValue(
        CustomFieldValue source,
        FieldVersion version,
        IReadOnlyDictionary<Guid, IReadOnlyList<FieldOption>> optionsByVersionId
    )
    {
        var efv = new EntityFieldValue
        {
            Id = source.Id,
            TenantId = source.TenantId,
            EntityTypeKey = source.EntityTypeKey,
            OwnerEntityId = source.OwnerEntityId,
            FieldDefinitionId = source.CustomFieldId,
            FieldVersionId = version.Id,
            ConcurrencyStamp = Guid.NewGuid(),
        };

        // Registry-driven options-ownership check replaces hardcoded type comparisons,
        // allowing options-bearing types to be evaluated via the registered value type handler.
        if (_registry.OwnsOptions(version.ValueType) && source.ValueText is not null)
        {
            // D12: write BOTH ValueText and ValueOptionId.
            efv.ValueText = source.ValueText;
            if (optionsByVersionId.TryGetValue(version.Id, out var candidateOptions))
            {
                // Duplicate LabelEn across two options of the same version is
                // legal (positional keys, not label-derived) -- ordering by
                // SortOrder before FirstOrDefault makes the match deterministic
                // (lowest SortOrder / display order wins), same tie-break
                // SaveEntityCustomFieldValuesCommandHandler's own dual-write uses
                // for this exact lookup, instead of depending on
                // GetByVersionIdsAsync's unspecified row order. Status filter is
                // required, not incidental: UpdateCustomFieldCommandHandler and
                // RepairFieldDefinitionTwinsCommandHandler both leave superseded
                // FieldOption rows in place as Deactivated rather than deleting
                // them, so an unfiltered label match could resolve to a
                // Deactivated twin of the same label.
                efv.ValueOptionId = candidateOptions
                    .Where(o => o.Status == FieldOptionStatus.Active)
                    .OrderBy(o => o.SortOrder)
                    .FirstOrDefault(o =>
                        string.Equals(o.LabelEn, source.ValueText, StringComparison.Ordinal)
                    )
                    ?.Id;
            }
        }
        else
        {
            efv.ValueText = source.ValueText;
            efv.ValueNumber = source.ValueNumber;
            efv.ValueBoolean = source.ValueBoolean;
            efv.ValueDate = source.ValueDate;
        }

        return efv;
    }
}
