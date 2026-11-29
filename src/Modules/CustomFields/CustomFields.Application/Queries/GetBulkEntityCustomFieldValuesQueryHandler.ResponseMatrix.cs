using CustomFields.Application.DTOs;
using CustomFields.Application.Helpers;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;

namespace CustomFields.Application.Queries;

/// <summary>
/// Represents the GetBulkEntityCustomFieldValuesQueryHandler type.
/// </summary>
public sealed partial class GetBulkEntityCustomFieldValuesQueryHandler
{
    /// <summary>
    /// Constructs the response matrix mapping owner IDs to their dictionary of custom field values,
    /// filtering out any values hidden by visibility rules while keeping column definitions intact.
    /// </summary>
    /// <param name="definitions">The custom field definitions in scope.</param>
    /// <param name="verifiedIds">The list of verified entity owner GUIDs.</param>
    /// <param name="idsByGuid">Lookup mapping GUIDs to their original client ID strings.</param>
    /// <param name="useCutover">Whether the query is reading from the primary entity field values store.</param>
    /// <param name="entityValuesByOwner">Entity values mapped by owner and field definition ID.</param>
    /// <param name="valuesByOwner">Fallback custom field values mapped by owner and field definition ID.</param>
    /// <param name="ruleInputs">Active field visibility rules to evaluate for conditional hiding.</param>
    /// <returns>The aggregated bulk custom field values response matrix.</returns>
    private BulkEntityCustomFieldValuesResponse BuildResponseMatrix(
        IReadOnlyList<CustomField> definitions,
        IReadOnlyList<Guid> verifiedIds,
        IReadOnlyDictionary<Guid, string> idsByGuid,
        bool useCutover,
        Dictionary<Guid, Dictionary<Guid, EntityFieldValue>> entityValuesByOwner,
        Dictionary<Guid, Dictionary<Guid, CustomFieldValue>> valuesByOwner,
        IReadOnlyList<FieldVisibilityRuleInput> ruleInputs
    )
    {
        var response = new Dictionary<string, IReadOnlyDictionary<string, object?>>();
        var hiddenByOwnerId = new Dictionary<string, IReadOnlySet<string>>();
        foreach (var ownerId in verifiedIds)
        {
            var rawId = idsByGuid[ownerId];
            var byKey = new Dictionary<string, object?>();

            if (useCutover)
            {
                var fieldMap =
                    entityValuesByOwner.GetValueOrDefault(ownerId)
                    ?? new Dictionary<Guid, EntityFieldValue>();
                foreach (var definition in definitions)
                {
                    byKey[definition.Key] = ToScalar(
                        definition,
                        fieldMap.GetValueOrDefault(definition.Id)
                    );
                }
            }
            else
            {
                var fieldMap =
                    valuesByOwner.GetValueOrDefault(ownerId)
                    ?? new Dictionary<Guid, CustomFieldValue>();
                foreach (var definition in definitions)
                {
                    byKey[definition.Key] = ToScalar(
                        definition,
                        fieldMap.GetValueOrDefault(definition.Id)
                    );
                }
            }

            if (ruleInputs.Count > 0)
            {
                // A separate case-insensitive view rather than making `byKey` itself
                // OrdinalIgnoreCase. The evaluator's contract requires case-insensitive lookup,
                // but `byKey` is a response payload whose keys come from the database,
                // where Key uniqueness is provider-collation-dependent. Two definitions could
                // differ only by case, and an OrdinalIgnoreCase dictionary would throw building it.
                // Indexer assignment into this view overwrites instead, which degrades one pair
                // rather than failing the whole request.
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
                            // Server-side enforcement: the cell comes back empty.
                            // The parallel hidden-key channel notifies the client of the reason.
                            byKey[definition.Key] = null;
                        }
                    }

                    hiddenByOwnerId[rawId] = visibility.HiddenFieldKeys;
                }
            }

            response[rawId] = byKey;
        }

        // Columns are deliberately not rule-filtered: a column exists once per result set while
        // visibility varies per row, so dropping one would hide the field for every record because it
        // was hidden for one. Every surviving definition keeps its column and its per-owner entry.
        return new BulkEntityCustomFieldValuesResponse(
            definitions.Select(ToColumn).ToList(),
            response,
            hiddenByOwnerId.Count == 0 ? null : hiddenByOwnerId
        );
    }

    /// <summary>
    /// Projects a domain custom field definition into a client column metadata response.
    /// </summary>
    /// <param name="definition">The custom field definition to project.</param>
    /// <returns>The serialized column metadata response.</returns>
    private CustomFieldColumnResponse ToColumn(CustomField definition) =>
        new(
            _idEncryption.Encrypt(definition.Id),
            definition.Key,
            definition.LabelEn,
            definition.LabelAr,
            definition.ValueType,
            _registry.OwnsOptions(definition.ValueType)
                ? CustomFieldOptionsParser.ParseOptions(definition.Options)
                : null,
            // The options parser keeps English and Arabic option lists positionally aligned.
            // A field with no Arabic translations yields an empty array rather than a ragged one.
            _registry.OwnsOptions(definition.ValueType)
                ? CustomFieldOptionsParser.ParseOptions(definition.OptionsAr)
                : null,
            definition.SortOrder,
            definition.Sensitivity
        );

    /// <summary>
    /// Safely projects a custom field value into a client-facing scalar representation.
    /// Uses safe lookup to prevent an invalid persisted value type from breaking the entire batch.
    /// Masks values as "••••••••" when sensitivity is Confidential or Restricted.
    /// </summary>
    /// <param name="definition">The parent field definition.</param>
    /// <param name="value">The legacy custom field value row, if present.</param>
    /// <returns>The projected scalar value, or null if absent or unmapped.</returns>
    private object? ToScalar(CustomField definition, CustomFieldValue? value)
    {
        if (
            value is null
            || !_registry.TryGet(definition.ValueType, out var handler)
            || handler is null
        )
        {
            return null;
        }

        var scalar = handler.Project(value.ToReader());
        if (
            definition.Sensitivity >= CustomFields.Domain.Enums.FieldSensitivity.Confidential
            && scalar is not null
            && !string.IsNullOrEmpty(scalar.ToString())
        )
        {
            return "••••••••";
        }

        return scalar;
    }

    /// <summary>
    /// Safely projects an entity field value into a client-facing scalar representation.
    /// Uses safe lookup to prevent an invalid persisted value type from breaking the entire batch.
    /// Masks values as "••••••••" when sensitivity is Confidential or Restricted.
    /// </summary>
    /// <param name="definition">The parent field definition.</param>
    /// <param name="value">The entity field value row, if present.</param>
    /// <returns>The projected scalar value, or null if absent or unmapped.</returns>
    private object? ToScalar(CustomField definition, EntityFieldValue? value)
    {
        if (
            value is null
            || !_registry.TryGet(definition.ValueType, out var handler)
            || handler is null
        )
        {
            return null;
        }

        var scalar = handler.Project(value.ToReader());
        if (
            definition.Sensitivity >= CustomFields.Domain.Enums.FieldSensitivity.Confidential
            && scalar is not null
            && !string.IsNullOrEmpty(scalar.ToString())
        )
        {
            return "••••••••";
        }

        return scalar;
    }
}
