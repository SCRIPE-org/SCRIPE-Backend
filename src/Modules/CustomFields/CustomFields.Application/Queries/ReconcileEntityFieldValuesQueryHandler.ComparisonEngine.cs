using CustomFields.Application.Abstractions;
using CustomFields.Application.Helpers;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Queries;

internal sealed record ReconciliationComparisonResult(
    int SelectWithNonBlankSource,
    int SelectWithResolvedOptionId,
    List<Guid> LabelMismatches,
    List<Guid> ScalarMismatches,
    List<Guid> JoinKeyMismatches,
    List<Guid> MultiSelectChildLabelMismatches,
    List<Guid> MultiSelectChildTenantMismatches);

/// <summary>
/// Encapsulates the per-row scalar, join-key, and option-label comparison logic
/// between source CustomFieldValue rows and target EntityFieldValue rows.
/// </summary>
internal sealed class ReconciliationComparisonEngine
{
    private readonly IValueTypeHandlerRegistry _registry;

    public ReconciliationComparisonEngine(IValueTypeHandlerRegistry registry)
    {
        _registry = registry;
    }

    public ReconciliationComparisonResult Compare(
        IReadOnlyList<CustomFieldValue> sourceValues,
        IReadOnlyDictionary<Guid, EntityFieldValue> targetById,
        IReadOnlyDictionary<Guid, CustomFieldValueType> valueTypeByVersionId,
        IReadOnlyDictionary<Guid, string> targetOptionLabels,
        IReadOnlyDictionary<Guid, List<EntityFieldValueOption>> childOptionsByParentId)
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

            var hasValueType = valueTypeByVersionId.TryGetValue(target.FieldVersionId, out var valueType);
            var isSelect = target.ValueOptionId is not null || (hasValueType && _registry.OwnsOptions(valueType));
            var isMultiSelect = hasValueType && valueType == CustomFieldValueType.MultiSelect;

            var scalarsMatch = source.ToReader() == target.ToReader();
            if (!scalarsMatch)
            {
                scalarMismatches.Add(source.Id);
            }

            var joinKeysMatch = target.FieldDefinitionId == source.CustomFieldId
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
                    .Select(c => targetOptionLabels.TryGetValue(c.FieldOptionId, out var label) ? label : string.Empty)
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

                if (targetOptionLabels.TryGetValue(optionId, out var label)
                    && !string.Equals(label, source.ValueText, StringComparison.Ordinal))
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
            multiSelectChildTenantMismatches);
    }
}
