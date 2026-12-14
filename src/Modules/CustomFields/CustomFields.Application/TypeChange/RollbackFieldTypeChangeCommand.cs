using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.TypeChange;

/// <summary>
/// Undoes one <see cref="ChangeFieldTypeCommand"/> run, restoring every value it converted (Wave 6
/// row 6.2's fourth gate clause: "restores the prior state exactly").
/// </summary>
/// <param name="JobRunId">
/// The handle returned by the change that is being undone. There is no way to list runs and no way to
/// discover one — a caller either has the handle from the operation they performed, or they do not get
/// to roll anything back. That is the whole access model for the snapshot store.
/// </param>
/// <summary>
/// Represents the RollbackFieldTypeChangeCommand type.
/// </summary>
public sealed record RollbackFieldTypeChangeCommand(Guid JobRunId)
    : ICommand<RollbackFieldTypeChangeResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";

    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// The outcome of a rollback.
/// </summary>
/// <param name="SnapshotsFound">How many snapshots the run captured.</param>
/// <param name="Restored">How many values were written back.</param>
/// <param name="ValuesGone">
/// Snapshots whose value row no longer exists. Reported rather than treated as success: the row was
/// deleted after the conversion, so its prior state cannot be restored and somebody needs to know.
/// </param>
/// <param name="Unreadable">
/// Snapshots whose payload could not be deserialized. Should always be zero; a non-zero count means
/// the store has been corrupted and the rollback is incomplete.
/// </param>
/// <param name="TypeReverted">
/// Whether the field's declared type was moved back. False when the snapshots disagree about which
/// field they came from, which is a corruption signal rather than a normal outcome.
/// </param>
/// <summary>
/// Represents the RollbackFieldTypeChangeResult type.
/// </summary>
public sealed record RollbackFieldTypeChangeResult(
    int SnapshotsFound,
    int Restored,
    int ValuesGone,
    int Unreadable,
    bool TypeReverted
);

/// <summary>
/// Reads the P-9 snapshots for one job run and writes each prior state back.
///
/// <para>
/// <b>Reports partial failure loudly rather than reporting success.</b> A rollback that silently
/// skipped an unreadable snapshot, or a value row that had since been deleted, would tell an operator
/// their data was restored while leaving converted values in place. Every such case is counted and
/// returned, and the counts are the point of the result type.
/// </para>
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

    public RollbackFieldTypeChangeCommandHandler(
        IFieldValueSnapshotRepository snapshots,
        IEntityFieldValueRepository values,
        ICustomFieldRepository fields,
        IFieldDefinitionRepository definitions,
        IFieldVersionRepository versions,
        ICustomFieldsUnitOfWork uow,
        ICurrentUser currentUser,
        ILogger<RollbackFieldTypeChangeCommandHandler> logger,
        IRlsElevationScope? rlsElevation = null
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

        // Cross-tenant by necessity: this command runs with no tenant context, so reading through the
        // ambient filter would return only null-tenant snapshots and "restore" nothing for every real
        // tenant while reporting success. See FieldValueSnapshot for why that is safe here.
        var snapshots = await _snapshots.GetByJobRunIgnoringTenantAsync(request.JobRunId, ct);
        if (snapshots.Count == 0)
        {
            // Indistinguishable from an expired window on purpose. Either way there is nothing to
            // restore, and telling a caller which one it was would confirm that a given run id once
            // existed.
            return Error.NotFound(
                ErrorCodes.NotFound,
                "No restorable snapshots exist for that run. It may have expired."
            );
        }

        var restored = 0;
        var valuesGone = 0;
        var unreadable = 0;

        foreach (var snapshot in snapshots)
        {
            var prior = FieldValuePriorState.Deserialize(snapshot.PriorStateJson);
            if (prior is null)
            {
                unreadable++;
                _logger.LogError(
                    "Snapshot {SnapshotId} for run {JobRunId} could not be read. The value it covers "
                        + "has NOT been restored.",
                    snapshot.Id,
                    request.JobRunId
                );
                continue;
            }

            // Tracked and cross-tenant, for the same reason as the snapshot read: the job has no tenant
            // context and these rows must be mutated.
            //
            // GetByIdIgnoringTenantAsync, NOT the base FindAsync. FindAsync is
            // DbSet.Where(!IsDeleted).Where(predicate) with no IgnoreQueryFilters, so it still applies
            // the ambient tenant filter -- and this comment used to sit above exactly that call. For a
            // platform-owned field, whose values the forward conversion deliberately read across every
            // tenant, the filtered read matched nothing, restored nothing, and let the declared type
            // revert on its own, stranding the data in a column the field no longer claims.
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

            prior.RestoreOnto(value);
            _values.Update(value);
            restored++;
        }

        // SECOND HALF OF THE SAME GUARD. Reverting the declared type is only correct when the values
        // actually moved back with it. If every snapshot failed to restore, flipping the type anyway
        // produces the precise state this command exists to undo -- a field declaring one type while
        // its data sits in another column -- except arrived at by the recovery path, which is the one
        // an operator runs when something has already gone wrong. Refuse the flip and report it, so a
        // half-applied rollback is visible instead of silently baked in.
        //
        // Restored > 0 is the condition, not Restored == snapshots.Count: a partial restore has moved
        // real data back and must have its type follow, and the caller is told what was skipped
        // through ValuesGone/Unreadable.
        if (restored == 0)
        {
            _logger.LogError(
                "Rollback of run {JobRunId} restored none of its {Found} values ({Gone} rows gone, "
                    + "{Unreadable} snapshots unreadable). The declared type was NOT reverted, because "
                    + "reverting it without the data would leave the field unreadable.",
                request.JobRunId,
                snapshots.Count,
                valuesGone,
                unreadable
            );

            return Result.Success(
                new RollbackFieldTypeChangeResult(
                    SnapshotsFound: snapshots.Count,
                    Restored: 0,
                    ValuesGone: valuesGone,
                    Unreadable: unreadable,
                    TypeReverted: false
                )
            );
        }

        // The declared type has to go back too, or the restored values sit in columns the field no
        // longer claims to use -- the same invisible-data state the change command's dry run exists to
        // prevent, arrived at from the other direction.
        var typeReverted = await RevertTypeAsync(snapshots, ct);

        await _uow.SaveChangesAsync(ct);

        _logger.LogWarning(
            "Rollback of run {JobRunId}: {Restored} of {Found} values restored, {Gone} rows gone, "
                + "{Unreadable} snapshots unreadable, type reverted: {Reverted}.",
            request.JobRunId,
            restored,
            snapshots.Count,
            valuesGone,
            unreadable,
            typeReverted
        );

        return Result.Success(
            new RollbackFieldTypeChangeResult(
                SnapshotsFound: snapshots.Count,
                Restored: restored,
                ValuesGone: valuesGone,
                Unreadable: unreadable,
                TypeReverted: typeReverted
            )
        );
    }
}
