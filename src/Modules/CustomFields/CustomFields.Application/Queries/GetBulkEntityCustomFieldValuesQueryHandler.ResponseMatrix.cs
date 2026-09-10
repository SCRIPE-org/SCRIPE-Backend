using CustomFields.Application.DTOs;
using CustomFields.Application.Helpers;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.Queries;

public sealed partial class GetBulkEntityCustomFieldValuesQueryHandler
{
    private BulkEntityCustomFieldValuesResponse BuildResponseMatrix(
        IReadOnlyList<CustomField> definitions,
        IReadOnlyList<Guid> verifiedIds,
        IReadOnlyDictionary<Guid, string> idsByGuid,
        bool useCutover,
        Dictionary<Guid, Dictionary<Guid, EntityFieldValue>> entityValuesByOwner,
        Dictionary<Guid, Dictionary<Guid, CustomFieldValue>> valuesByOwner,
        IReadOnlyList<FieldVisibilityRuleInput> ruleInputs)
    {
        var response = new Dictionary<string, IReadOnlyDictionary<string, object?>>();
        var hiddenByOwnerId = new Dictionary<string, IReadOnlySet<string>>();
        foreach (var ownerId in verifiedIds)
        {
            var rawId = idsByGuid[ownerId];
            var byKey = new Dictionary<string, object?>();

            if (useCutover)
            {
                var fieldMap = entityValuesByOwner.GetValueOrDefault(ownerId)
                    ?? new Dictionary<Guid, EntityFieldValue>();
                foreach (var definition in definitions)
                {
                    byKey[definition.Key] = ToScalar(definition, fieldMap.GetValueOrDefault(definition.Id));
                }
            }
            else
            {
                var fieldMap = valuesByOwner.GetValueOrDefault(ownerId)
                    ?? new Dictionary<Guid, CustomFieldValue>();
                foreach (var definition in definitions)
                {
                    byKey[definition.Key] = ToScalar(definition, fieldMap.GetValueOrDefault(definition.Id));
                }
            }

            if (ruleInputs.Count > 0)
            {
                // A SEPARATE case-insensitive view rather than making `byKey` itself
                // OrdinalIgnoreCase. The evaluator's contract requires case-insensitive lookup
                // (ruling R16), but `byKey` is a response payload whose keys come from the database,
                // where Key uniqueness is provider-collation-dependent -- so two definitions CAN
                // differ only by case, and an OrdinalIgnoreCase dictionary would throw building it.
                // Indexer assignment into this view overwrites instead, which degrades one contrived
                // pair rather than failing the whole request.
                var comparable = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (var pair in byKey)
                {
                    comparable[pair.Key] = pair.Value;
                }

                var visibility = _visibility.Evaluate(ruleInputs, comparable);
                if (visibility.HiddenFieldKeys.Count > 0)
                {
                    foreach (var definition in definitions)
                    {
                        if (visibility.HiddenFieldKeys.Contains(definition.Key))
                        {
                            // The server-side control: the cell comes back empty. The parallel
                            // hidden-key channel below only tells the client WHY.
                            byKey[definition.Key] = null;
                        }
                    }

                    hiddenByOwnerId[rawId] = visibility.HiddenFieldKeys;
                }
            }

            response[rawId] = byKey;
        }

        // Columns are deliberately NOT rule-filtered: a column exists once per result set while
        // visibility varies per row, so dropping one would hide the field for every record because it
        // was hidden for one. Every surviving definition keeps its column and its per-owner entry.
        return new BulkEntityCustomFieldValuesResponse(
            definitions.Select(ToColumn).ToList(),
            response,
            hiddenByOwnerId.Count == 0 ? null : hiddenByOwnerId);
    }

    // Wave 2 Step 2.1 Task 9: registry-driven Options-ownership check
    // (SelectOptionsOwnership.OwnsOptions), replacing the hardcoded
    // `== CustomFieldValueType.Select` this gate used to compare directly.
    private CustomFieldColumnResponse ToColumn(CustomField definition) => new(
        _idEncryption.Encrypt(definition.Id),
        definition.Key,
        definition.LabelEn,
        definition.LabelAr,
        definition.ValueType,
        _registry.OwnsOptions(definition.ValueType)
            ? CustomFieldOptionsParser.ParseOptions(definition.Options)
            : null,
        // Same ownership gate and the same parser, so the two lists are derived identically and stay
        // positionally aligned. A field with no Arabic translations yields an empty array rather than
        // a ragged one.
        _registry.OwnsOptions(definition.ValueType)
            ? CustomFieldOptionsParser.ParseOptions(definition.OptionsAr)
            : null,
        definition.SortOrder);

    // TryGet (not Get): the response for this whole batch (up to MaxOwnerIds = 100
    // owners) is only returned after the full nested owner/definition loop above
    // completes. ValueType lives on the shared field definition, so Get() throwing
    // InvalidOperationException on one corrupt/out-of-range persisted ValueType would
    // discard every unrelated owner's data in the batch, not just the one field --
    // strictly worse than the single-owner handler's equivalent case (task-8 review
    // Item 1). Falling back to null instead reproduces CustomFieldScalarExtractor's
    // deleted `_ => null` default arm exactly for that one field/owner cell.
    private object? ToScalar(CustomField definition, CustomFieldValue? value) =>
        value is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null
            ? handler.Project(value.ToReader())
            : null;

    private object? ToScalar(CustomField definition, EntityFieldValue? value) =>
        value is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null
            ? handler.Project(value.ToReader())
            : null;
}
