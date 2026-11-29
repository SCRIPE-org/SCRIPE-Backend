using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Represents the SaveEntityCustomFieldValuesCommandHandler type.
/// </summary>
public sealed partial class SaveEntityCustomFieldValuesCommandHandler
{
    /// <summary>
    /// Encapsulates dual-write synchronization from CustomFieldValue to EntityFieldValue,
    /// including option resolution and diff-based child option rows synchronization.
    /// </summary>
    private sealed class EntityFieldValueSynchronizer
    {
        private readonly IEntityFieldValueRepository _entityFieldValues;
        private readonly IEntityFieldValueOptionRepository _entityFieldValueOptions;
        private readonly IValueTypeHandlerRegistry _registry;
        private readonly IFieldEncryptionService? _fieldEncryption;

        /// <summary>
        /// Initializes a new instance of the <see cref="EntityFieldValueSynchronizer"/> class.
        /// </summary>
        public EntityFieldValueSynchronizer(
            IEntityFieldValueRepository entityFieldValues,
            IEntityFieldValueOptionRepository entityFieldValueOptions,
            IValueTypeHandlerRegistry registry,
            IFieldEncryptionService? fieldEncryption = null
        )
        {
            _entityFieldValues = entityFieldValues;
            _entityFieldValueOptions = entityFieldValueOptions;
            _registry = registry;
            _fieldEncryption = fieldEncryption;
        }

        /// <summary>
        /// Synchronizes a custom field value into its typed EntityFieldValue twin, resolving single/multi options.
        /// </summary>
        /// <param name="definition">The custom field definition.</param>
        /// <param name="row">The legacy CustomFieldValue entity.</param>
        /// <param name="version">The active FieldVersion schema.</param>
        /// <param name="validatedScalar">The validated parsed scalar value.</param>
        /// <param name="optionsByVersionId">Lookup dictionary of field options.</param>
        /// <param name="existingEntityFieldValueIds">Lookup dictionary of existing entity field value twins.</param>
        /// <param name="existingChildOptionsByEfvId">Lookup dictionary of existing child multi-option rows.</param>
        /// <param name="handler">The value type handler for writing.</param>
        /// <param name="ct">Cancellation token.</param>
        public async Task SyncDualWriteAsync(
            CustomField definition,
            CustomFieldValue row,
            FieldVersion version,
            object? validatedScalar,
            IReadOnlyDictionary<Guid, IReadOnlyList<FieldOption>> optionsByVersionId,
            IReadOnlyDictionary<Guid, EntityFieldValue> existingEntityFieldValueIds,
            IReadOnlyDictionary<Guid, List<EntityFieldValueOption>> existingChildOptionsByEfvId,
            IValueTypeHandler handler,
            CancellationToken ct
        )
        {
            var efvIsNew = !existingEntityFieldValueIds.TryGetValue(row.Id, out var efv);
            efv ??= new EntityFieldValue
            {
                Id = row.Id,
                TenantId = row.TenantId,
                EntityTypeKey = row.EntityTypeKey,
                OwnerEntityId = row.OwnerEntityId,
                FieldDefinitionId = definition.Id,
                FieldVersionId = version.Id,
                ConcurrencyStamp = Guid.NewGuid(), // D11: set once, never regenerated on update
            };

            handler.Write(validatedScalar, efv.ToWriter());

            if (
                _fieldEncryption != null
                && definition.Sensitivity >= CustomFields.Domain.Enums.FieldSensitivity.Confidential
            )
            {
                efv.ValueText = row.ValueText;
                efv.ValueLongText = row.ValueLongText;
            }

            efv.ValueOptionId = null;

            IReadOnlyList<(Guid FieldOptionId, string Label)> desiredChildRows = Array.Empty<(
                Guid,
                string
            )>();

            if (
                _registry.OwnsOptions(definition.ValueType)
                && optionsByVersionId.TryGetValue(version.Id, out var candidateOptions)
            )
            {
                switch (validatedScalar)
                {
                    case string singleLabel:
                        efv.ValueOptionId = OptionResolution.ResolveSingle(
                            candidateOptions,
                            singleLabel
                        );
                        break;

                    case IReadOnlyList<string> multiLabels:
                        desiredChildRows = OptionResolution.ResolveMany(
                            candidateOptions,
                            multiLabels
                        );
                        break;
                }
            }

            await ReplaceChildOptionRowsAsync(
                efv,
                desiredChildRows,
                existingChildOptionsByEfvId,
                ct
            );

            if (efvIsNew)
            {
                await _entityFieldValues.AddAsync(efv, ct);
            }
        }

        /// <summary>
        /// Replaces child multi-option rows for an entity field value using a diff-based synchronization strategy.
        /// </summary>
        private async Task ReplaceChildOptionRowsAsync(
            EntityFieldValue efv,
            IReadOnlyList<(Guid FieldOptionId, string Label)> desired,
            IReadOnlyDictionary<Guid, List<EntityFieldValueOption>> existingByEfvId,
            CancellationToken ct
        )
        {
            var existing = existingByEfvId.TryGetValue(efv.Id, out var rows)
                ? rows
                : new List<EntityFieldValueOption>();

            if (existing.Count == 0 && desired.Count == 0)
            {
                return;
            }

            var existingByOptionId = existing.ToDictionary(o => o.FieldOptionId);
            var desiredIds = new HashSet<Guid>(desired.Select(d => d.FieldOptionId));

            foreach (var stale in existing.Where(o => !desiredIds.Contains(o.FieldOptionId)))
            {
                _entityFieldValueOptions.Delete(stale);
            }

            for (var i = 0; i < desired.Count; i++)
            {
                var (fieldOptionId, label) = desired[i];
                if (existingByOptionId.TryGetValue(fieldOptionId, out var keep))
                {
                    keep.SortOrder = i;
                    keep.OptionLabelSnapshot = label;
                }
                else
                {
                    await _entityFieldValueOptions.AddAsync(
                        new EntityFieldValueOption
                        {
                            Id = Guid.NewGuid(),
                            TenantId = efv.TenantId,
                            EntityFieldValueId = efv.Id,
                            FieldOptionId = fieldOptionId,
                            SortOrder = i,
                            OptionLabelSnapshot = label,
                        },
                        ct
                    );
                }
            }
        }
    }
}
