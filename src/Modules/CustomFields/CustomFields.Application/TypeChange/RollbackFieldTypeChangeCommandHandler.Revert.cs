using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Post-conversion reconciliation and declared-type reversion helpers for
/// <see cref="RollbackFieldTypeChangeCommandHandler"/>.
/// </summary>
public sealed partial class RollbackFieldTypeChangeCommandHandler
{
    private const int ReconciliationBatchSize = 500;

    private static CustomFieldValueType? ResolvePriorType(
        IReadOnlyList<FieldValuePriorState> priors
    )
    {
        var declared = priors.Select(p => p.PriorValueType).FirstOrDefault(t => t is not null);
        return declared ?? InferFromColumnFamily(priors);
    }

    private async Task<(
        CustomField? Field,
        FieldDefinition? Twin,
        FieldVersion? Published,
        Error? Error
    )> LoadAndValidateTargetAsync(
        Guid jobRunId,
        IReadOnlyList<FieldValueSnapshot> snapshots,
        IReadOnlyList<Guid> definitionIds,
        IReadOnlyList<FieldValuePriorState> validPriors,
        CancellationToken ct
    )
    {
        if (definitionIds.Count != 1)
        {
            return (
                null,
                null,
                null,
                Core.Application.Common.Error.NotFound(
                    ErrorCodes.NotFound,
                    "No restorable snapshots exist for that run. It may have expired."
                )
            );
        }

        var fieldId = definitionIds[0];
        var maxCapturedAtUtc = snapshots.Max(s => s.CapturedAtUtc);
        if (
            await _snapshots.HasNewerRunForFieldIgnoringTenantAsync(
                fieldId,
                jobRunId,
                maxCapturedAtUtc,
                ct
            )
        )
        {
            return (
                null,
                null,
                null,
                Core.Application.Common.Error.Conflict(
                    ErrorCodes.OperationConflict,
                    "A newer field type change has superseded this run; rollback was refused."
                )
            );
        }

        var field = await _fields.GetByIdIgnoringTenantAsync(fieldId, ct);
        if (field is null || field.TenantId != _currentUser.TenantId)
        {
            return (
                null,
                null,
                null,
                Core.Application.Common.Error.NotFound(
                    ErrorCodes.NotFound,
                    "No restorable snapshots exist for that run. It may have expired."
                )
            );
        }

        var targetTypes = validPriors
            .Where(p => p.TargetValueType.HasValue)
            .Select(p => p.TargetValueType!.Value)
            .Distinct()
            .ToList();
        if (targetTypes.Count == 1 && field.ValueType != targetTypes[0])
        {
            return (
                null,
                null,
                null,
                Core.Application.Common.Error.Conflict(
                    ErrorCodes.OperationConflict,
                    "The field's current type no longer matches this conversion run; rollback was refused."
                )
            );
        }

        FieldDefinition? twin = null;
        FieldVersion? published = null;
        var twins = await _definitions.FindAsync(
            d =>
                d.EntityTypeKey == field.EntityTypeKey
                && d.StableKey == field.Key
                && d.TenantId == field.TenantId,
            ct
        );
        twin = twins.FirstOrDefault();
        if (twin is not null)
        {
            published = (await _versions.GetByDefinitionIdsAsync([twin.Id], ct))
                .Where(v => v.Status == FieldVersionStatus.Published)
                .OrderByDescending(v => v.VersionNumber)
                .FirstOrDefault();
            if (
                published is not null
                && targetTypes.Count == 1
                && published.ValueType != targetTypes[0]
            )
            {
                return (
                    null,
                    null,
                    null,
                    Core.Application.Common.Error.Conflict(
                        ErrorCodes.OperationConflict,
                        "The field's published version type no longer matches this conversion run; rollback was refused."
                    )
                );
            }
        }

        return (field, twin, published, null);
    }

    private async Task<(
        List<EntityFieldValue> PostConversionRows,
        Error? Failure
    )> PreparePostConversionRowsAsync(
        Guid jobRunId,
        CustomField? field,
        CustomFieldValueType? priorType,
        IReadOnlyList<FieldValueSnapshot> snapshots,
        CancellationToken ct
    )
    {
        var postConversionRows = new List<EntityFieldValue>();
        if (field is null || priorType is null)
        {
            return (postConversionRows, null);
        }

        var snapshotValueIds = snapshots.Select(s => s.EntityFieldValueId).ToHashSet();
        var currentType = field.ValueType;

        for (var skip = 0; ; skip += ReconciliationBatchSize)
        {
            var batch = await _values.GetPageByDefinitionIgnoringTenantAsync(
                field.Id,
                skip,
                ReconciliationBatchSize,
                ct
            );
            if (batch.Count == 0)
            {
                break;
            }

            foreach (var row in batch)
            {
                if (
                    snapshotValueIds.Contains(row.Id)
                    || RollbackValueConversionHelper.IsValueEmpty(row)
                )
                {
                    continue;
                }

                var outcome = RollbackValueConversionHelper.TryConvertPostConversionValue(
                    RollbackValueConversionHelper.CloneForDryRun(row),
                    currentType,
                    priorType.Value
                );
                if (!outcome.Converted)
                {
                    return (
                        [],
                        Error.Conflict(
                            ErrorCodes.ValidationFailed,
                            $"Cannot roll back run {jobRunId}: post-conversion value {row.Id} "
                                + $"cannot convert back to {priorType}. Nothing has been changed."
                        )
                    );
                }

                postConversionRows.Add(row);
            }

            if (batch.Count < ReconciliationBatchSize)
            {
                break;
            }
        }

        return (postConversionRows, null);
    }

    private bool RevertType(
        IReadOnlyList<Guid> definitionIds,
        CustomField? field,
        FieldDefinition? twin,
        FieldVersion? published,
        CustomFieldValueType? resolved
    )
    {
        if (definitionIds.Count != 1)
        {
            _logger.LogError(
                "Run covers {Count} field definitions; expected exactly one. The declared type was "
                    + "not reverted.",
                definitionIds.Count
            );
            return false;
        }

        if (resolved is null)
        {
            _logger.LogWarning(
                "Neither a recorded prior type nor a populated value column could establish what this "
                    + "field's type was before the change. Values were restored; the declared type was not "
                    + "reverted."
            );
            return false;
        }

        if (field is null)
        {
            return false;
        }

        field.ValueType = resolved.Value;
        _fields.Update(field);

        if (twin is not null)
        {
            _definitions.AdvanceConcurrencyStamp(twin);
        }

        if (published is not null)
        {
            _versions.UpdateValueTypeWithConcurrencyToken(published, resolved.Value);
        }

        return true;
    }

    private static CustomFieldValueType? InferFromColumnFamily(
        IEnumerable<FieldValuePriorState> priors
    ) => priors.Select(InferType).FirstOrDefault(t => t is not null);

    private static CustomFieldValueType? InferType(FieldValuePriorState prior)
    {
        if (prior.ValueLongText is not null)
            return CustomFieldValueType.LongText;
        if (prior.ValueDateOnly is not null)
            return CustomFieldValueType.Date;
        if (prior.ValueDate is not null)
            return CustomFieldValueType.DateTime;
        if (prior.ValueBoolean is not null)
            return CustomFieldValueType.Boolean;
        if (prior.SelectedOptionIds.Count > 0)
            return CustomFieldValueType.MultiSelect;
        if (prior.ValueOptionId is not null)
            return CustomFieldValueType.Select;
        if (prior.ValueCurrencyCode is not null)
            return CustomFieldValueType.Currency;
        if (prior.ValueNumber is not null)
            return CustomFieldValueType.Number;
        if (prior.ValueText is not null)
            return CustomFieldValueType.Text;
        return null;
    }
}
