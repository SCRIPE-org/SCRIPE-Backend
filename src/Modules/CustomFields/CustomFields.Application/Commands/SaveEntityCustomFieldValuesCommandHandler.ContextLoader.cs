using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

/// <summary>
/// Represents the SaveEntityCustomFieldValuesCommandHandler type.
/// </summary>
public sealed partial class SaveEntityCustomFieldValuesCommandHandler
{
    /// <summary>
    /// Encapsulates the pre-loaded schema definitions, options, existing custom field values,
    /// and computed visibility evaluation results.
    /// </summary>
    private sealed class SaveCustomFieldValuesLoadedContext
    {
        public IReadOnlyDictionary<Guid, FieldVersion> VersionsByDefinitionId { get; }
        public IReadOnlyDictionary<Guid, IReadOnlyList<FieldOption>> OptionsByVersionId { get; }
        public IReadOnlyDictionary<Guid, CustomFieldValue> ExistingByFieldId { get; }
        public IReadOnlyDictionary<Guid, EntityFieldValue> ExistingEntityFieldValueIds { get; }
        public IReadOnlyDictionary<
            Guid,
            List<EntityFieldValueOption>
        > ExistingChildOptionsByEfvId { get; }
        public IReadOnlySet<string> HiddenKeys { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="SaveCustomFieldValuesLoadedContext"/> class.
        /// </summary>
        public SaveCustomFieldValuesLoadedContext(
            IReadOnlyDictionary<Guid, FieldVersion> versionsByDefinitionId,
            IReadOnlyDictionary<Guid, IReadOnlyList<FieldOption>> optionsByVersionId,
            IReadOnlyDictionary<Guid, CustomFieldValue> existingByFieldId,
            IReadOnlyDictionary<Guid, EntityFieldValue> existingEntityFieldValueIds,
            IReadOnlyDictionary<Guid, List<EntityFieldValueOption>> existingChildOptionsByEfvId,
            IReadOnlySet<string> hiddenKeys
        )
        {
            VersionsByDefinitionId = versionsByDefinitionId;
            OptionsByVersionId = optionsByVersionId;
            ExistingByFieldId = existingByFieldId;
            ExistingEntityFieldValueIds = existingEntityFieldValueIds;
            ExistingChildOptionsByEfvId = existingChildOptionsByEfvId;
            HiddenKeys = hiddenKeys;
        }
    }

    /// <summary>
    /// Pre-loads versions, options, existing custom field values, entity field values,
    /// and computes the visibility rules pre-pass for <see cref="SaveEntityCustomFieldValuesCommandHandler"/>.
    /// </summary>
    private sealed class SaveCustomFieldValuesContextLoader
    {
        private readonly IFieldVersionRepository _fieldVersions;
        private readonly IFieldOptionRepository _fieldOptions;
        private readonly ICustomFieldValueRepository _values;
        private readonly IEntityFieldValueRepository _entityFieldValues;
        private readonly IEntityFieldValueOptionRepository _entityFieldValueOptions;
        private readonly IFieldVisibilityRuleLoader _visibilityRules;
        private readonly IFieldVisibilityEvaluator _visibility;
        private readonly IValueTypeHandlerRegistry _registry;
        private readonly ILogger _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="SaveCustomFieldValuesContextLoader"/> class.
        /// </summary>
        public SaveCustomFieldValuesContextLoader(
            IFieldVersionRepository fieldVersions,
            IFieldOptionRepository fieldOptions,
            ICustomFieldValueRepository values,
            IEntityFieldValueRepository entityFieldValues,
            IEntityFieldValueOptionRepository entityFieldValueOptions,
            IFieldVisibilityRuleLoader visibilityRules,
            IFieldVisibilityEvaluator visibility,
            IValueTypeHandlerRegistry registry,
            ILogger logger
        )
        {
            _fieldVersions = fieldVersions;
            _fieldOptions = fieldOptions;
            _values = values;
            _entityFieldValues = entityFieldValues;
            _entityFieldValueOptions = entityFieldValueOptions;
            _visibilityRules = visibilityRules;
            _visibility = visibility;
            _registry = registry;
            _logger = logger;
        }

        /// <summary>
        /// Asynchronously loads active field versions, options, existing values, and evaluated hidden field keys.
        /// </summary>
        /// <param name="entityTypeKey">The target entity type key.</param>
        /// <param name="ownerId">The owner entity ID.</param>
        /// <param name="definitions">Collection of active custom fields.</param>
        /// <param name="request">The incoming save command.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>A loaded context record containing all pre-fetched entities and visibility results.</returns>
        public async Task<SaveCustomFieldValuesLoadedContext> LoadAsync(
            string entityTypeKey,
            Guid ownerId,
            IReadOnlyList<CustomField> definitions,
            SaveEntityCustomFieldValuesCommand request,
            CancellationToken ct
        )
        {
            var definitionIds = definitions.Select(d => d.Id).ToList();
            var versionsByDefinitionId = (
                await _fieldVersions.GetByDefinitionIdsAsync(definitionIds, ct)
            )
                .Where(v => v.Status == FieldVersionStatus.Published)
                .GroupBy(v => v.FieldDefinitionId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.VersionNumber).First());

            var versionIds = versionsByDefinitionId.Values.Select(v => v.Id).ToList();
            var optionsByVersionId = (await _fieldOptions.GetByVersionIdsAsync(versionIds, ct))
                .GroupBy(o => o.FieldVersionId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<FieldOption>)g.ToList());

            var existingByFieldId = (await _values.GetByOwnerAsync(entityTypeKey, ownerId, ct))
                .GroupBy(v => v.CustomFieldId)
                .ToDictionary(
                    g => g.Key,
                    g => g.OrderByDescending(v => v.TenantId.HasValue).First()
                );

            var existingEntityFieldValueIds = (
                await _entityFieldValues.GetByOwnerAsync(entityTypeKey, ownerId, ct)
            ).ToDictionary(v => v.Id);

            var existingChildOptionsByEfvId = (
                await _entityFieldValueOptions.GetByEntityFieldValueIdsAsync(
                    existingEntityFieldValueIds.Keys.ToList(),
                    ct
                )
            )
                .GroupBy(o => o.EntityFieldValueId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var hiddenKeys = await ResolveRuleHiddenKeysAsync(
                definitions,
                versionsByDefinitionId,
                existingByFieldId,
                request,
                ct
            );

            return new SaveCustomFieldValuesLoadedContext(
                versionsByDefinitionId,
                optionsByVersionId,
                existingByFieldId,
                existingEntityFieldValueIds,
                existingChildOptionsByEfvId,
                hiddenKeys
            );
        }

        /// <summary>
        /// Evaluates visibility rules against submitted and existing field values to identify fields hidden from input.
        /// </summary>
        private async Task<IReadOnlySet<string>> ResolveRuleHiddenKeysAsync(
            IReadOnlyList<CustomField> definitions,
            IReadOnlyDictionary<Guid, FieldVersion> versionsByDefinitionId,
            IReadOnlyDictionary<Guid, CustomFieldValue> existingByFieldId,
            SaveEntityCustomFieldValuesCommand request,
            CancellationToken ct
        )
        {
            var inputs = await _visibilityRules.LoadAsync(definitions, versionsByDefinitionId, ct);
            if (inputs.Count == 0)
            {
                return FieldVisibilityResult.NothingHidden.HiddenFieldKeys;
            }

            var postMergeValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var definition in definitions)
            {
                if (!_registry.TryGet(definition.ValueType, out var handler) || handler is null)
                {
                    continue;
                }

                if (request.Values.TryGetValue(definition.Key, out var raw))
                {
                    var (extracted, wasExtractable) = handler.Parse(raw);
                    postMergeValues[definition.Key] = wasExtractable ? extracted : null;
                }
                else if (existingByFieldId.TryGetValue(definition.Id, out var storedRow))
                {
                    postMergeValues[definition.Key] = handler.Project(storedRow.ToReader());
                }
                else
                {
                    postMergeValues[definition.Key] = null;
                }
            }

            var result = _visibility.Evaluate(inputs, postMergeValues);

            foreach (var diagnostic in result.Diagnostics)
            {
                _logger.LogDebug(
                    "Visibility rules: custom field {FieldKey} on {EntityTypeKey} is hidden for this "
                        + "record by rule {RuleId} -- {Reason}",
                    diagnostic.FieldKey,
                    request.EntityTypeKey,
                    diagnostic.RuleId,
                    diagnostic.Reason
                );
            }

            return result.HiddenFieldKeys;
        }
    }
}
