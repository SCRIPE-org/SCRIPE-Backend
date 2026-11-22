using CustomFields.Application.Abstractions;
using CustomFields.Application.Helpers;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Queries;

/// <summary>
/// Aggregated metric outcomes from reconciling custom field values against entity field values.
/// </summary>
/// <param name="SelectWithNonBlankSource">Count of Select fields with non-empty source values.</param>
/// <param name="SelectWithResolvedOptionId">Count of Select fields where the option ID was successfully resolved.</param>
/// <param name="LabelMismatches">List of custom field value IDs where option labels differed.</param>
/// <param name="ScalarMismatches">List of custom field value IDs where scalar values differed.</param>
/// <param name="JoinKeyMismatches">List of custom field value IDs where tenant or owner join keys differed.</param>
/// <param name="MultiSelectChildLabelMismatches">List of MultiSelect value IDs with child label mismatches.</param>
/// <param name="MultiSelectChildTenantMismatches">List of MultiSelect value IDs with child tenant mismatches.</param>
internal sealed record ReconciliationComparisonResult(
    int SelectWithNonBlankSource,
    int SelectWithResolvedOptionId,
    List<Guid> LabelMismatches,
    List<Guid> ScalarMismatches,
    List<Guid> JoinKeyMismatches,
    List<Guid> MultiSelectChildLabelMismatches,
    List<Guid> MultiSelectChildTenantMismatches
);

/// <summary>
/// Encapsulates the per-row scalar, join-key, and option-label comparison logic
/// between source CustomFieldValue rows and target EntityFieldValue rows.
/// </summary>
internal sealed class ReconciliationComparisonEngine
{
    private readonly IValueTypeHandlerRegistry _registry;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReconciliationComparisonEngine"/> class.
    /// </summary>
    /// <param name="registry">The custom field value type handler registry.</param>
    public ReconciliationComparisonEngine(IValueTypeHandlerRegistry registry)
    {
        _registry = registry;
    }

    /// <summary>
    /// Performs deep structural and scalar comparisons between source legacy rows and target entity rows.
    /// </summary>
    /// <param name="sourceValues">The legacy custom field values.</param>
    /// <param name="targetById">Lookup dictionary of target entity field values by ID.</param>
    /// <param name="valueTypeByVersionId">Lookup dictionary of value types by field version ID.</param>
    /// <param name="targetOptionLabels">Lookup dictionary of option labels by option ID.</param>
    /// <param name="childOptionsByParentId">Multi-select child option relationships grouped by parent ID.</param>
    /// <returns>The aggregated reconciliation comparison result metrics.</returns>
    public ReconciliationComparisonResult Compare(
        IReadOnlyList<CustomFieldValue> sourceValues,
        IReadOnlyDictionary<Guid, EntityFieldValue> targetById,
        IReadOnlyDictionary<Guid, CustomFieldValueType> valueTypeByVersionId,
        IReadOnlyDictionary<Guid, string> targetOptionLabels,
        IReadOnlyDictionary<Guid, List<EntityFieldValueOption>> childOptionsByParentId
    )
    {
        var selectWithNonBlankSource = 0;
        var selectWithResolvedOptionId = 0;
        var labelMismatches = new List<Guid>();
        var scalarMismatches = new List<Guid>();
        var joinKeyMismatches = new List<Guid>();
        var multiSelectChildLabelMismatches = new List<Guid>();
        var multiSelectChildTenantMismatches = new List<Guid>();

        foreach (var source in sourceValues.Where(v => targetById.ContainsKey(v.Id)))
        {
            var target = targetById[source.Id];

            var hasValueType = valueTypeByVersionId.TryGetValue(
                target.FieldVersionId,
                out var valueType
            );
            var isSelect =
                target.ValueOptionId is not null
                || (hasValueType && _registry.OwnsOptions(valueType));
            var isMultiSelect = hasValueType && valueType == CustomFieldValueType.MultiSelect;

            var scalarsMatch = source.ToReader() == target.ToReader();
            if (!scalarsMatch)
            {
                scalarMismatches.Add(source.Id);
            }

            var joinKeysMatch =
                target.FieldDefinitionId == source.CustomFieldId
                && target.OwnerEntityId == source.OwnerEntityId
                && target.EntityTypeKey == source.EntityTypeKey
                && target.TenantId == source.TenantId;

            if (!joinKeysMatch)
            {
                joinKeyMismatches.Add(source.Id);
            }

            if (isMultiSelect)
            {
                var children = childOptionsByParentId.TryGetValue(target.Id, out var childList)
                    ? childList
                    : new List<EntityFieldValueOption>();

                if (children.Any(c => c.TenantId != target.TenantId))
                {
                    multiSelectChildTenantMismatches.Add(source.Id);
                }

                var sourceLabels = CustomFieldOptionsParser.ParseOptions(source.ValueText);
                var childLabels = children
                    .Select(c =>
                        targetOptionLabels.TryGetValue(c.FieldOptionId, out var label)
                            ? label
                            : string.Empty
                    )
                    .ToArray();

                if (!childLabels.SequenceEqual(sourceLabels, StringComparer.Ordinal))
                {
                    multiSelectChildLabelMismatches.Add(source.Id);
                }
            }

            if (!isSelect || string.IsNullOrWhiteSpace(source.ValueText))
            {
                continue;
            }

            selectWithNonBlankSource++;

            if (target.ValueOptionId is { } optionId)
            {
                selectWithResolvedOptionId++;

                if (
                    targetOptionLabels.TryGetValue(optionId, out var label)
                    && !string.Equals(label, source.ValueText, StringComparison.Ordinal)
                )
                {
                    labelMismatches.Add(source.Id);
                }
            }
        }

        return new ReconciliationComparisonResult(
            selectWithNonBlankSource,
            selectWithResolvedOptionId,
            labelMismatches,
            scalarMismatches,
            joinKeyMismatches,
            multiSelectChildLabelMismatches,
            multiSelectChildTenantMismatches
        );
    }
}
