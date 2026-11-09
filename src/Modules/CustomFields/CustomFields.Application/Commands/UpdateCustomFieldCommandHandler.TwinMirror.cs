using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Represents the UpdateCustomFieldCommandHandler type.
/// </summary>
public sealed partial class UpdateCustomFieldCommandHandler
{
    /// <summary>
    /// Encapsulates the twin synchronization and option reconcile logic
    /// for <see cref="UpdateCustomFieldCommandHandler"/>.
    /// </summary>
    private sealed class UpdateCustomFieldTwinMirror
    {
        private readonly IFieldDefinitionRepository _fieldDefinitions;
        private readonly IFieldVersionRepository _fieldVersions;
        private readonly IFieldOptionRepository _fieldOptions;
        private readonly IValueTypeHandlerRegistry _registry;

        /// <summary>
        /// Initializes a new instance of the <see cref="UpdateCustomFieldTwinMirror"/> class.
        /// </summary>
        public UpdateCustomFieldTwinMirror(
            IFieldDefinitionRepository fieldDefinitions,
            IFieldVersionRepository fieldVersions,
            IFieldOptionRepository fieldOptions,
            IValueTypeHandlerRegistry registry
        )
        {
            _fieldDefinitions = fieldDefinitions;
            _fieldVersions = fieldVersions;
            _fieldOptions = fieldOptions;
            _registry = registry;
        }

        /// <summary>
        /// Synchronizes changes from the updated custom field entity to its blueprint twin definition, version, and options.
        /// </summary>
        /// <param name="entity">The updated custom field entity.</param>
        /// <param name="twin">The corresponding twin field definition.</param>
        /// <param name="resolvedFieldGroupId">The resolved field group ID or null if unassigned.</param>
        /// <param name="ct">Cancellation token.</param>
        public async Task MirrorAsync(
            CustomField entity,
            FieldDefinition? twin,
            Guid? resolvedFieldGroupId,
            CancellationToken ct
        )
        {
            if (twin is null)
            {
                return;
            }

            twin.LabelEn = entity.LabelEn;
            twin.LabelAr = entity.LabelAr;
            twin.IsRequired = entity.IsRequired;
            twin.SortOrder = entity.SortOrder;
            twin.IsActive = entity.IsActive; // Preserved in dedicated column
            twin.Sensitivity = entity.Sensitivity;
            twin.IsExportable = entity.IsExportable;
            // Full-replace semantics: a request without a FieldGroupId clears the assignment
            twin.FieldGroupId = resolvedFieldGroupId;
            _fieldDefinitions.Update(twin);

            var versions = await _fieldVersions.GetByDefinitionIdsAsync(new[] { twin.Id }, ct);
            var publishedVersion = versions
                .Where(v => v.Status == FieldVersionStatus.Published)
                .OrderByDescending(v => v.VersionNumber)
                .FirstOrDefault();

            // No Published version on an already-existing twin shouldn't
            // happen (D7's backdated-Published convention stamps every
            // twin Published at creation) -- but if it ever does, mirror
            // only the definition-level fields above and skip the
            // version/options half rather than fail the whole request.
            if (publishedVersion is null)
            {
                return;
            }

            publishedVersion.PlaceholderEn = entity.PlaceholderEn;
            publishedVersion.PlaceholderAr = entity.PlaceholderAr;
            _fieldVersions.Update(publishedVersion);

            // Task-3 fix round (Finding 1): positional in-place reconcile,
            // NOT delete-then-reinsert. FieldOption is ISoftDeletable --
            // BaseDbContext.HandleAuditableEntities() turns a Deleted
            // entry into Modified + IsDeleted=true, so DeleteRange never
            // physically removes the row. The unique index on
            // (FieldVersionId, Key) has no HasFilter on any provider, so
            // a soft-deleted "opt-1" still occupies that key and a fresh
            // insert of "opt-1" throws a unique-constraint violation --
            // every edit of a twinned Select field with options would
            // 500. FieldOption.Key ("opt-{i+1}", minted positionally by
            // BuildOptions) is deterministic per version, so it's a
            // stable diff handle: match existing rows to the desired set
            // by Key, update matches in place (preserving their Id --
            // EntityFieldValue.ValueOptionId is a real FK to it, so a
            // no-op label edit must not orphan every stored Select
            // value), add only rows beyond the existing count, and
            // deactivate the tail surplus when the new count shrinks.
            var existingOptions = await _fieldOptions.GetByVersionIdsAsync(
                new[] { publishedVersion.Id },
                ct
            );
            // Registry-driven options-ownership check determines whether this value type manages selectable options.
            var desiredOptions = _registry.OwnsOptions(entity.ValueType)
                ? FieldDefinitionBundleBuilder.BuildOptions(
                    entity.Options,
                    publishedVersion.Id,
                    entity.TenantId,
                    entity.OptionsAr
                )
                : (IReadOnlyList<FieldOption>)Array.Empty<FieldOption>();

            var liveByKey = existingOptions.ToDictionary(o => o.Key, StringComparer.Ordinal);
            var toAdd = new List<FieldOption>();
            foreach (var desired in desiredOptions)
            {
                if (liveByKey.TryGetValue(desired.Key, out var live))
                {
                    live.LabelEn = desired.LabelEn;
                    live.LabelAr = desired.LabelAr;
                    live.SortOrder = desired.SortOrder;
                    live.Status = FieldOptionStatus.Active;
                    _fieldOptions.Update(live);
                }
                else
                {
                    toAdd.Add(desired);
                }
            }

            // Task-3 fix round 2 (residual bug): surplus rows are marked
            // Deactivated, never soft-deleted via DeleteRange.
            var desiredKeys = desiredOptions.Select(o => o.Key).ToHashSet(StringComparer.Ordinal);
            var surplus = existingOptions.Where(o => !desiredKeys.Contains(o.Key)).ToList();
            foreach (var deactivated in surplus)
            {
                deactivated.Status = FieldOptionStatus.Deactivated;
                _fieldOptions.Update(deactivated);
            }
            if (toAdd.Count > 0)
            {
                await _fieldOptions.AddRangeAsync(toAdd, ct);
            }
        }
    }
}
