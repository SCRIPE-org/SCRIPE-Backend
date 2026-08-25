using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Localization;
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
public sealed record RollbackFieldTypeChangeCommand(Guid JobRunId)
    : ICommand<RollbackFieldTypeChangeResult>, IInvalidatesCache, IRequireFeature
{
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
public sealed record RollbackFieldTypeChangeResult(
    int SnapshotsFound,
    int Restored,
    int ValuesGone,
    int Unreadable,
    bool TypeReverted);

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
public sealed class RollbackFieldTypeChangeCommandHandler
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

    public RollbackFieldTypeChangeCommandHandler(
        IFieldValueSnapshotRepository snapshots,
        IEntityFieldValueRepository values,
        ICustomFieldRepository fields,
        IFieldDefinitionRepository definitions,
        IFieldVersionRepository versions,
        ICustomFieldsUnitOfWork uow,
        ICurrentUser currentUser,
        ILogger<RollbackFieldTypeChangeCommandHandler> logger)
    {
        _snapshots = snapshots;
        _values = values;
        _fields = fields;
        _definitions = definitions;
        _versions = versions;
        _uow = uow;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<Result<RollbackFieldTypeChangeResult>> Handle(
        RollbackFieldTypeChangeCommand request, CancellationToken ct)
    {
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, "Rolling back a field type change requires a Super Admin.");
        }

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
                "No restorable snapshots exist for that run. It may have expired.");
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
                    snapshot.Id, request.JobRunId);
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
                    snapshot.EntityFieldValueId, request.JobRunId);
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
                request.JobRunId, snapshots.Count, valuesGone, unreadable);

            return Result.Success(new RollbackFieldTypeChangeResult(
                SnapshotsFound: snapshots.Count,
                Restored: 0,
                ValuesGone: valuesGone,
                Unreadable: unreadable,
                TypeReverted: false));
        }

        // The declared type has to go back too, or the restored values sit in columns the field no
        // longer claims to use -- the same invisible-data state the change command's dry run exists to
        // prevent, arrived at from the other direction.
        var typeReverted = await RevertTypeAsync(snapshots, ct);

        await _uow.SaveChangesAsync(ct);

        _logger.LogWarning(
            "Rollback of run {JobRunId}: {Restored} of {Found} values restored, {Gone} rows gone, "
            + "{Unreadable} snapshots unreadable, type reverted: {Reverted}.",
            request.JobRunId, restored, snapshots.Count, valuesGone, unreadable, typeReverted);

        return Result.Success(new RollbackFieldTypeChangeResult(
            SnapshotsFound: snapshots.Count,
            Restored: restored,
            ValuesGone: valuesGone,
            Unreadable: unreadable,
            TypeReverted: typeReverted));
    }

    /// <summary>
    /// Moves the field's declared type back to what it was recorded as being before the forward
    /// change.
    ///
    /// <para>
    /// Refuses when the run's snapshots name more than one field definition. One run changes one
    /// field, so several definitions in one run means the store is corrupt, and guessing which field to
    /// revert would be worse than leaving the type alone and saying so.
    /// </para>
    /// </summary>
    private async Task<bool> RevertTypeAsync(
        IReadOnlyList<Domain.Entities.FieldValueSnapshot> snapshots, CancellationToken ct)
    {
        var definitionIds = snapshots.Select(s => s.FieldDefinitionId).Distinct().ToList();
        if (definitionIds.Count != 1)
        {
            _logger.LogError(
                "Run covers {Count} field definitions; expected exactly one. The declared type was "
                + "not reverted.",
                definitionIds.Count);
            return false;
        }

        var fieldId = definitionIds[0];

        // NOT the FieldVersionId route: every snapshot's prior FieldVersionId points at the version
        // that was current before the change, but the change command updates that same version row
        // in place, so re-reading it now would show the NEW type, not the old one. The version is not
        // a usable source of truth here because it was never left untouched.
        var priors = snapshots
            .Select(s => FieldValuePriorState.Deserialize(s.PriorStateJson))
            .Where(p => p is not null)
            .Select(p => p!)
            .ToList();

        // Primary source: the declared type FieldValuePriorState.Capture recorded at the instant
        // before the forward change touched anything. This is exact -- it distinguishes Percent,
        // Rating and Number even though all three share ValueNumber, because it was read from the
        // field itself rather than guessed from a column afterward.
        var declared = priors.Select(p => p.PriorValueType).FirstOrDefault(t => t is not null);

        // Fallback for a snapshot captured before PriorValueType existed: infer the column family the
        // stored value populated. Ambiguous by nature (Number/Percent/Rating all share ValueNumber),
        // but it is what every snapshot could offer before this property existed, and a legacy
        // snapshot must still roll back rather than hard-fail.
        var resolved = declared ?? InferFromColumnFamily(priors);

        if (resolved is null)
        {
            _logger.LogWarning(
                "Neither a recorded prior type nor a populated value column could establish what this "
                + "field's type was before the change. Values were restored; the declared type was not "
                + "reverted.");
            return false;
        }

        var field = await _fields.GetByIdAsync(fieldId, ct);
        if (field is null)
        {
            return false;
        }

        field.ValueType = resolved.Value;
        _fields.Update(field);

        var twins = await _definitions.FindAsync(
            d => d.EntityTypeKey == field.EntityTypeKey && d.StableKey == field.Key, ct);
        var twin = twins.FirstOrDefault();
        if (twin is not null)
        {
            var published = (await _versions.GetByDefinitionIdsAsync([twin.Id], ct))
                .Where(v => v.Status == FieldVersionStatus.Published)
                .OrderByDescending(v => v.VersionNumber)
                .FirstOrDefault();

            if (published is not null)
            {
                published.ValueType = resolved.Value;
                _versions.Update(published);
            }
        }

        return true;
    }

    /// <summary>
    /// The fallback path for a snapshot with no recorded <see cref="FieldValuePriorState.PriorValueType"/>
    /// -- one written before that property existed. Tries every prior state in the run and uses the
    /// first that infers to something.
    /// </summary>
    private static CustomFieldValueType? InferFromColumnFamily(IEnumerable<FieldValuePriorState> priors) =>
        priors.Select(InferType).FirstOrDefault(t => t is not null);

    /// <summary>
    /// Which value type a captured prior state must have belonged to, from the column it populated.
    /// Only ever consulted as a fallback now -- see <see cref="InferFromColumnFamily"/> -- for a
    /// snapshot that predates <see cref="FieldValuePriorState.PriorValueType"/>.
    ///
    /// <para>
    /// Ambiguous by nature and honest about it. <c>ValueNumber</c> is shared by Number, Percent and
    /// Rating, and <c>ValueText</c> by Text and several format-validated types, so this cannot recover
    /// the exact member in those families — it recovers the column family. Returns null for an empty
    /// prior state, because a row that held nothing carries no evidence of its own type.
    /// </para>
    ///
    /// <para>
    /// The consequence is the one this file used to accept unconditionally and now only falls back to:
    /// for a legacy snapshot with no recorded <c>PriorValueType</c>, a Percent-to-Number rollback would
    /// still restore the declared type as Number rather than Percent. An operator would have to set
    /// that back by hand. Every snapshot captured going forward carries the exact answer instead.
    /// </para>
    /// </summary>
    private static CustomFieldValueType? InferType(FieldValuePriorState prior)
    {
        if (prior.ValueLongText is not null) return CustomFieldValueType.LongText;
        if (prior.ValueDateOnly is not null) return CustomFieldValueType.Date;
        if (prior.ValueDate is not null) return CustomFieldValueType.DateTime;
        if (prior.ValueBoolean is not null) return CustomFieldValueType.Boolean;
        if (prior.SelectedOptionIds.Count > 0) return CustomFieldValueType.MultiSelect;
        if (prior.ValueOptionId is not null) return CustomFieldValueType.Select;
        if (prior.ValueCurrencyCode is not null) return CustomFieldValueType.Currency;
        if (prior.ValueNumber is not null) return CustomFieldValueType.Number;
        if (prior.ValueText is not null) return CustomFieldValueType.Text;
        return null;
    }
}
