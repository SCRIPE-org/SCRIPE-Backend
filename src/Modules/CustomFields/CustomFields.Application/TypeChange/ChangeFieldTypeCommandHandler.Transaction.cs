using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Atomic execution-strategy transaction orchestration for
/// <see cref="ChangeFieldTypeCommandHandler"/>.
/// </summary>
public sealed partial class ChangeFieldTypeCommandHandler
{
    private async Task<Result<ChangeFieldTypeResult>> PersistConversionTransactionAsync(
        CustomField initialField,
        CustomFieldValueType sourceType,
        CustomFieldValueType targetType,
        ConversionKind kind,
        int total,
        CancellationToken ct
    )
    {
        var attempt = 0;
        var appliedRunId = Guid.Empty;
        var appliedConverted = 0;
        var appliedExpiresAt = default(DateTime);

        var txResult = await _uow.ExecuteInTransactionAsync<Result<ChangeFieldTypeResult>>(
            async token =>
            {
                attempt++;
                if (attempt > 1)
                {
                    _uow.ResetTracker();
                }

                var liveField =
                    attempt == 1
                        ? initialField
                        : await _fields.GetByIdAsync(initialField.Id, token);
                if (liveField is null || liveField.ValueType != sourceType)
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        "The field definition was modified concurrently; retry your request."
                    );
                }

                var jobRunId = Guid.NewGuid();
                var now = _clock.UtcNow;
                var expiresAt = now.Add(RetentionWindow);

                var (converted, applyError) = await ApplyConversionsAsync(
                    liveField,
                    sourceType,
                    targetType,
                    total,
                    jobRunId,
                    now,
                    expiresAt,
                    token
                );
                if (applyError is not null)
                {
                    return applyError;
                }

                // The declared type lives in two places -- the definition twin's version, and the CustomField
                // the admin surface reads. Both move, or the field disagrees with itself.
                liveField.ValueType = targetType;
                _fields.Update(liveField);
                await ApplyToTwinAsync(liveField, targetType, token);

                try
                {
                    await _uow.SaveChangesAsync(token);
                }
                catch (Exception ex) when (_uow.IsConcurrencyConflict(ex))
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        "The field definition was modified concurrently; retry your request."
                    );
                }

                // Supersede earlier rollback handles inside the same atomic transaction so neither unkeyed
                // requests commit without a JobRunId nor failed SaveChanges expire prior runs.
                await _snapshots.ExpireRunsForFieldIgnoringTenantAsync(
                    liveField.Id,
                    jobRunId,
                    now,
                    token
                );

                appliedRunId = jobRunId;
                appliedConverted = converted;
                appliedExpiresAt = expiresAt;
                return Result.Success(
                    new ChangeFieldTypeResult(
                        JobRunId: jobRunId,
                        Kind: kind,
                        Examined: total,
                        Converted: converted,
                        Refusals: [],
                        TotalRefusals: 0,
                        Applied: true
                    )
                );
            },
            ct
        );

        if (txResult.IsSuccess)
        {
            _logger.LogWarning(
                "Field {FieldId} type changed from {From} to {To}. {Converted} values converted. "
                    + "Rollback handle {JobRunId}, valid until {ExpiresAt:O}.",
                initialField.Id,
                sourceType,
                targetType,
                appliedConverted,
                appliedRunId,
                appliedExpiresAt
            );
        }

        return txResult;
    }
}
