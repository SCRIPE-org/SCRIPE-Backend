using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Reads the P-9 snapshots for one job run, reconciles any post-conversion live values atomically,
/// and restores each prior state before reverting the field's declared type.
/// </summary>
public sealed partial class RollbackFieldTypeChangeCommandHandler
    : IRequestHandler<RollbackFieldTypeChangeCommand, Result<RollbackFieldTypeChangeResult>>
{
    private readonly IFieldValueSnapshotRepository _snapshots;
    private readonly IEntityFieldValueRepository _values;
    private readonly ICustomFieldRepository _fields;
    private readonly IFieldDefinitionRepository _definitions;
    private readonly IFieldVersionRepository _versions;
    private readonly ICustomFieldsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<RollbackFieldTypeChangeCommandHandler> _logger;
    private readonly IRlsElevationScope? _rlsElevation;
    private readonly IDateTimeProvider? _clock;

    public RollbackFieldTypeChangeCommandHandler(
        IFieldValueSnapshotRepository snapshots,
        IEntityFieldValueRepository values,
        ICustomFieldRepository fields,
        IFieldDefinitionRepository definitions,
        IFieldVersionRepository versions,
        ICustomFieldsUnitOfWork uow,
        ICurrentUser currentUser,
        ILogger<RollbackFieldTypeChangeCommandHandler> logger,
        IRlsElevationScope? rlsElevation = null,
        IDateTimeProvider? clock = null
    )
    {
        _snapshots = snapshots;
        _values = values;
        _fields = fields;
        _definitions = definitions;
        _versions = versions;
        _uow = uow;
        _currentUser = currentUser;
        _logger = logger;
        _rlsElevation = rlsElevation;
        _clock = clock;
    }

    public async Task<Result<RollbackFieldTypeChangeResult>> Handle(
        RollbackFieldTypeChangeCommand request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Rolling back a field type change requires a Super Admin."
            );
        }

        using var rlsScope =
            !_currentUser.TenantId.HasValue
            && (
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "CustomFields.RollbackFieldTypeChange"
                )
                : null;

        var snapshots = await _snapshots.GetByJobRunIgnoringTenantAsync(request.JobRunId, ct);
        var utcNow = _clock?.UtcNow ?? DateTime.UtcNow;
        if (snapshots.Count == 0 || snapshots.Any(s => s.ExpiresAtUtc <= utcNow))
        {
            // Indistinguishable from an unknown run on purpose so callers cannot probe whether an
            // expired job handle ever existed.
            return Error.NotFound(
                ErrorCodes.NotFound,
                "No restorable snapshots exist for that run. It may have expired."
            );
        }

        var parsed = snapshots
            .Select(s => (Snapshot: s, Prior: FieldValuePriorState.Deserialize(s.PriorStateJson)))
            .ToList();
        var unreadableCount = parsed.Count(p => p.Prior is null);
        if (unreadableCount > 0)
        {
            _logger.LogError(
                "Rollback of run {JobRunId} refused: {Unreadable} of {Found} snapshot(s) could not "
                    + "be deserialized. Leaving values and field type unchanged.",
                request.JobRunId,
                unreadableCount,
                snapshots.Count
            );
            return Error.Conflict(
                ErrorCodes.ValidationFailed,
                $"Cannot roll back run {request.JobRunId}: {unreadableCount} snapshot(s) are "
                    + "unreadable. Nothing has been changed."
            );
        }

        var validPriors = parsed.Select(p => p.Prior!).ToList();
        var definitionIds = snapshots.Select(s => s.FieldDefinitionId).Distinct().ToList();
        var resolvedPriorType = ResolvePriorType(validPriors);

        var (field, twin, published, targetError) = await LoadAndValidateTargetAsync(
            request.JobRunId,
            snapshots,
            definitionIds,
            validPriors,
            ct
        );
        if (targetError is not null)
        {
            return targetError;
        }

        var valuesGone = 0;
        var snapshotRestores = new List<(EntityFieldValue Value, FieldValuePriorState Prior)>();

        foreach (var (snapshot, prior) in parsed)
        {
            var value = await _values.GetByIdIgnoringTenantAsync(snapshot.EntityFieldValueId, ct);
            if (value is null)
            {
                valuesGone++;
                _logger.LogWarning(
                    "Value {ValueId} from run {JobRunId} no longer exists; its prior state cannot be "
                        + "restored.",
                    snapshot.EntityFieldValueId,
                    request.JobRunId
                );
                continue;
            }

            snapshotRestores.Add((value, prior!));
        }

        if (snapshotRestores.Count == 0)
        {
            _logger.LogError(
                "Rollback of run {JobRunId} restored none of its {Found} values ({Gone} rows gone). "
                    + "The declared type was NOT reverted.",
                request.JobRunId,
                snapshots.Count,
                valuesGone
            );

            return Result.Success(
                new RollbackFieldTypeChangeResult(
                    SnapshotsFound: snapshots.Count,
                    Restored: 0,
                    ValuesGone: valuesGone,
                    Unreadable: 0,
                    TypeReverted: false
                )
            );
        }

        var (postConversionRows, postConversionFailure) = await PreparePostConversionRowsAsync(
            request.JobRunId,
            field,
            resolvedPriorType,
            snapshots,
            ct
        );
        if (postConversionFailure is not null)
        {
            return postConversionFailure;
        }

        if (definitionIds.Count == 1)
        {
            var nowCheck = _clock?.UtcNow ?? DateTime.UtcNow;
            var freshSnapshots = await _snapshots.GetByJobRunIgnoringTenantAsync(
                request.JobRunId,
                ct
            );
            if (
                await _snapshots.HasNewerRunForFieldIgnoringTenantAsync(
                    definitionIds[0],
                    request.JobRunId,
                    snapshots.Max(s => s.CapturedAtUtc),
                    ct
                )
                || freshSnapshots.Count == 0
                || freshSnapshots.Any(s => s.ExpiresAtUtc <= nowCheck)
            )
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    "A newer field type change has superseded this run; rollback was refused."
                );
            }
        }

        foreach (var (value, prior) in snapshotRestores)
        {
            prior.RestoreOnto(value);
            _values.Update(value);
        }

        foreach (var postRow in postConversionRows)
        {
            RollbackValueConversionHelper.TryConvertPostConversionValue(
                postRow,
                field!.ValueType,
                resolvedPriorType!.Value
            );
            _values.Update(postRow);
        }

        var restored = snapshotRestores.Count;
        var typeReverted = RevertType(definitionIds, field, twin, published, resolvedPriorType);

        try
        {
            await _uow.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (_uow.IsConcurrencyConflict(ex))
        {
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                "The field definition was modified concurrently; rollback was refused."
            );
        }

        _logger.LogWarning(
            "Rollback of run {JobRunId}: {Restored} of {Found} values restored, {PostConverted} "
                + "post-conversion values reconciled, {Gone} rows gone, type reverted: {Reverted}.",
            request.JobRunId,
            restored,
            snapshots.Count,
            postConversionRows.Count,
            valuesGone,
            typeReverted
        );

        return Result.Success(
            new RollbackFieldTypeChangeResult(
                SnapshotsFound: snapshots.Count,
                Restored: restored,
                ValuesGone: valuesGone,
                Unreadable: 0,
                TypeReverted: typeReverted
            )
        );
    }
}
