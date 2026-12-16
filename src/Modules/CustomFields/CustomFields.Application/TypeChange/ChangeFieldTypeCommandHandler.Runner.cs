using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Represents the ChangeFieldTypeCommandHandler type.
/// </summary>
public sealed partial class ChangeFieldTypeCommandHandler
{
    /// <summary>
    /// Walks every value and collects what would fail. Reads only — the entities it loads are tracked
    /// but never mutated, and no save happens on this path.
    /// </summary>
    private async Task<List<ConversionRefusal>> DryRunAsync(
        Guid definitionId,
        CustomFieldValueType from,
        CustomFieldValueType to,
        int total,
        CancellationToken ct
    )
    {
        var refusals = new List<ConversionRefusal>();

        for (var skip = 0; skip < total; skip += BatchSize)
        {
            var batch = await _values.GetPageByDefinitionIgnoringTenantAsync(
                definitionId,
                skip,
                BatchSize,
                ct
            );
            if (batch.Count == 0)
            {
                break;
            }

            var optionIds = await _valueOptions.GetOptionIdsByValueIdsIgnoringTenantAsync(
                batch.Select(v => v.Id).ToList(),
                ct
            );

            foreach (var value in batch)
            {
                var selected = optionIds.TryGetValue(value.Id, out var ids) ? ids : [];

                // Convert against a throwaway copy. Passing the tracked entity would mutate it, and a
                // dry run that dirties the change tracker is not a dry run -- the next SaveChanges
                // anywhere in the request would persist it.
                var probe = Clone(value);
                var outcome = ValueTypeConversion.Convert(probe, from, to, selected);

                if (!outcome.Converted)
                {
                    refusals.Add(
                        new ConversionRefusal(
                            value.Id,
                            value.OwnerEntityId,
                            outcome.Reason ?? "Cannot convert."
                        )
                    );
                }
            }
        }

        return refusals;
    }

    /// <summary>
    /// A detached copy carrying only the columns a conversion reads or writes. Not an EF-tracked
    /// entity, and never saved.
    /// </summary>
    private static EntityFieldValue Clone(EntityFieldValue source) =>
        new()
        {
            Id = source.Id,
            TenantId = source.TenantId,
            EntityTypeKey = source.EntityTypeKey,
            OwnerEntityId = source.OwnerEntityId,
            FieldDefinitionId = source.FieldDefinitionId,
            FieldVersionId = source.FieldVersionId,
            ValueText = source.ValueText,
            ValueNumber = source.ValueNumber,
            ValueBoolean = source.ValueBoolean,
            ValueDate = source.ValueDate,
            ValueDateOnly = source.ValueDateOnly,
            ValueTimeZoneId = source.ValueTimeZoneId,
            ValueLongText = source.ValueLongText,
            ValueCurrencyCode = source.ValueCurrencyCode,
            ValueOptionId = source.ValueOptionId,
        };

    /// <summary>
    /// Mirrors the new type onto the definition twin's published version.
    ///
    /// <para>
    /// Skipped rather than failed when no twin or no published version exists, matching what
    /// <c>UpdateCustomFieldCommandHandler</c> already does for the same situation: a twin-less field is
    /// a repair concern, and refusing the type change would leave the admin unable to fix anything.
    /// </para>
    /// </summary>
    private async Task ApplyToTwinAsync(
        CustomField field,
        CustomFieldValueType target,
        CancellationToken ct
    )
    {
        var twins = await _definitions.FindAsync(
            d =>
                d.EntityTypeKey == field.EntityTypeKey
                && d.StableKey == field.Key
                && d.TenantId == field.TenantId,
            ct
        );
        var twin = twins.FirstOrDefault();
        if (twin is null)
        {
            _logger.LogWarning(
                "Field {FieldId} has no definition twin; its version's ValueType was not updated.",
                field.Id
            );
            return;
        }

        // Rotate the twin's concurrency stamp unconditionally on type changes (matching RevertType)
        // so concurrent conversion vs rollback serialization applies even without a Published version.
        _definitions.AdvanceConcurrencyStamp(twin);

        var versions = await _versions.GetByDefinitionIdsAsync([twin.Id], ct);
        var published = versions
            .Where(v => v.Status == FieldVersionStatus.Published)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault();

        if (published is null)
        {
            _logger.LogWarning(
                "Definition twin {TwinId} has no Published version; ValueType was not updated.",
                twin.Id
            );
            return;
        }

        _versions.UpdateValueTypeWithConcurrencyToken(published, target);
    }

    private async Task<(int Converted, Error? Failure)> ApplyConversionsAsync(
        CustomField field,
        CustomFieldValueType sourceType,
        CustomFieldValueType targetType,
        int total,
        Guid jobRunId,
        DateTime now,
        DateTime expiresAt,
        CancellationToken ct
    )
    {
        var converted = 0;

        for (var skip = 0; skip < total; skip += BatchSize)
        {
            var batch = await _values.GetPageByDefinitionIgnoringTenantAsync(
                field.Id,
                skip,
                BatchSize,
                ct
            );
            if (batch.Count == 0)
            {
                break;
            }

            var optionIds = await _valueOptions.GetOptionIdsByValueIdsIgnoringTenantAsync(
                batch.Select(v => v.Id).ToList(),
                ct
            );

            foreach (var value in batch)
            {
                var selected = optionIds.TryGetValue(value.Id, out var ids) ? ids : [];

                // Snapshot BEFORE converting. Capturing afterwards would store the converted state and
                // make the rollback a no-op that reported success -- the single worst failure available
                // to this feature, because it looks like it worked.
                await _snapshots.AddAsync(
                    new FieldValueSnapshot
                    {
                        Id = Guid.NewGuid(),
                        TenantId = value.TenantId,
                        JobRunId = jobRunId,
                        EntityFieldValueId = value.Id,
                        FieldDefinitionId = field.Id,
                        PriorStateJson = FieldValuePriorState
                            .Capture(value, selected, sourceType, targetType)
                            .Serialize(),
                        CapturedAtUtc = now,
                        ExpiresAtUtc = expiresAt,
                    },
                    ct
                );

                var outcome = ValueTypeConversion.Convert(value, sourceType, targetType, selected);

                if (!outcome.Converted)
                {
                    // Unreachable: the dry run proved every row convertible. Treated as a hard failure
                    // rather than skipped, because reaching it means the data changed under us between
                    // the two phases and continuing would produce the mixed state both phases exist to
                    // prevent.
                    return (
                        0,
                        Error.Conflict(
                            ErrorCodes.ValidationFailed,
                            $"Value {value.Id} became unconvertible after the check passed "
                                + $"({outcome.Reason}). Nothing has been changed."
                        )
                    );
                }

                _values.Update(value);
                converted++;
            }
        }

        return (converted, null);
    }
}
