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
            d => d.EntityTypeKey == field.EntityTypeKey && d.StableKey == field.Key,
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

        published.ValueType = target;
        _versions.Update(published);
    }
}
