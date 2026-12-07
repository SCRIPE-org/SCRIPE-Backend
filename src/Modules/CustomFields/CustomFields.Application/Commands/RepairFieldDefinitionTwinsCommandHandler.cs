using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for RepairFieldDefinitionTwinsCommand -- Wave 1 Step 1.5 Part A
/// (D27(d)). Re-syncs every FieldDefinition/FieldVersion/FieldOption twin
/// that already exists against its live CustomField source's CURRENT state,
/// fixing twins created before this plan's Update dual-write (Task 3)
/// shipped and so never received any of its edits.
///
/// Batching (same idiom as BackfillEntityFieldValuesCommandHandler, D16):
/// one fresh DI scope per BATCH of up to 500 rows for the mutation half --
/// this could touch every field in the system, not just recently-edited
/// ones, so a single shared DbContext for the whole run risks the exact same
/// poisoned-tracker failure mode that handler's own doc comment describes
/// (EF Core does not revert entity state on a failed SaveChangesAsync, so a
/// single shared context would leave a failed batch's rows permanently stuck
/// in Modified state, poisoning every subsequent flush for the rest of the
/// run). The upfront read half (every live CustomField, every twin
/// FieldDefinition matching one of those live sources, every twin's
/// Published FieldVersion, every existing FieldOption) is loaded ONCE before
/// the batch loop starts, same as that handler's own upfront bulk reads --
/// only the write side is batched.
///
/// Options reconcile: uses the EXACT SAME positional in-place reconcile
/// pattern UpdateCustomFieldCommandHandler uses (Task 3, twice fixed) -- see
/// this command's own doc comment for why. All the entities mutated here
/// (twin FieldDefinition, its FieldVersion, its FieldOptions) are loaded
/// no-tracking in the OUTER scope and then attached via explicit
/// repository.Update()/AddRangeAsync() calls against a DIFFERENT (fresh,
/// per-batch) scope's repositories -- safe because a no-tracking-loaded
/// entity is a plain detached POCO with no DbContext affinity, exactly the
/// same "load no-tracking, mutate, explicit Update()" shape
/// UpdateCustomFieldCommandHandler's own FieldOption reconcile already uses
/// (just split across two different DbContext instances here instead of
/// one, since the read half runs once up front and the write half runs
/// per-batch in a fresh scope).
/// </summary>
public sealed class RepairFieldDefinitionTwinsCommandHandler
    : IRequestHandler<RepairFieldDefinitionTwinsCommand, Result<RepairSyncResult>>
{
    private const int BatchSize = 500;

    private readonly ICustomFieldRepository _customFields;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ICurrentUser _currentUser;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RepairFieldDefinitionTwinsCommandHandler> _logger;
    private readonly ILocalizer _l;

    public RepairFieldDefinitionTwinsCommandHandler(
        ICustomFieldRepository customFields,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IValueTypeHandlerRegistry registry,
        ICurrentUser currentUser,
        IServiceScopeFactory scopeFactory,
        ILogger<RepairFieldDefinitionTwinsCommandHandler> logger,
        ILocalizer localizer
    )
    {
        _customFields = customFields;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _registry = registry;
        _currentUser = currentUser;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result<RepairSyncResult>> Handle(
        RepairFieldDefinitionTwinsCommand request,
        CancellationToken ct
    )
    {
        // Defense in depth: the endpoint is [PermissionRequired] + [AdminOnly],
        // but a dangerous one-shot data operation re-checks server-side
        // authority in the handler too -- same idiom every prior one-shot ops
        // command in this module uses.
        if (
            !(
                _currentUser.IsSystemProtectedAdmin
                || (_currentUser.IsSuperAdmin && _currentUser.ClaimTenantId is null)
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.backfill.forbiddenNotSuperAdmin"]
            );
        }

        var sourceFields = await _customFields.GetAllLiveIgnoringTenantAsync(ct);

        // Only definitions matching a LIVE source's id -- a twin whose source
        // no longer exists live is an orphan (SweepOrphanedFieldDefinitionTwinsCommand's
        // job, not this one's).
        var twinsById = (
            await _fieldDefinitions.GetByIdsIgnoringTenantAsync(
                sourceFields.Select(f => f.Id).ToList(),
                ct
            )
        ).ToDictionary(d => d.Id);

        // GetByDefinitionIdsAsync returns every non-deleted FieldVersion
        // across ALL Status values, not just the current one -- filter to
        // Published and pick the latest by VersionNumber, same defensive
        // shape UpdateCustomFieldCommandHandler and
        // BackfillEntityFieldValuesCommandHandler both already use for this
        // exact lookup.
        var versionsByDefinitionId = (
            await _fieldVersions.GetByDefinitionIdsAsync(twinsById.Keys, ct)
        )
            .Where(v => v.Status == FieldVersionStatus.Published)
            .GroupBy(v => v.FieldDefinitionId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.VersionNumber).First());

        var optionsByVersionId = (
            await _fieldOptions.GetByVersionIdsAsync(
                versionsByDefinitionId.Values.Select(v => v.Id).ToList(),
                ct
            )
        )
            .GroupBy(o => o.FieldVersionId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<FieldOption>)g.ToList());

        var repaired = 0;
        var skippedNoTwin = 0;
        var failures = new List<RepairFailureDetail>();

        // Fresh DI scope per BATCH (not per row -- Step 1.2's idiom, too
        // costly at real field volume; not a single shared context for the
        // whole run either -- see this class's own doc comment for why).
        var pending = new List<(CustomField Source, FieldDefinition Twin)>(BatchSize);

        async Task FlushBatchAsync()
        {
            if (pending.Count == 0)
            {
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var definitions =
                scope.ServiceProvider.GetRequiredService<IFieldDefinitionRepository>();
            var versions = scope.ServiceProvider.GetRequiredService<IFieldVersionRepository>();
            var options = scope.ServiceProvider.GetRequiredService<IFieldOptionRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<ICustomFieldsUnitOfWork>();

            foreach (var (source, twin) in pending)
            {
                twin.LabelEn = source.LabelEn;
                twin.LabelAr = source.LabelAr;
                twin.IsRequired = source.IsRequired;
                twin.SortOrder = source.SortOrder;
                twin.IsActive = source.IsActive; // D27: own column, never mapped onto Status
                definitions.Update(twin);

                if (!versionsByDefinitionId.TryGetValue(twin.Id, out var version))
                {
                    // No Published version on an already-existing twin --
                    // same defensive skip UpdateCustomFieldCommandHandler
                    // uses: mirror only the definition-level fields above and
                    // move on rather than fail the whole row.
                    continue;
                }

                version.PlaceholderEn = source.PlaceholderEn;
                version.PlaceholderAr = source.PlaceholderAr;
                versions.Update(version);

                var existingOptions = optionsByVersionId.TryGetValue(version.Id, out var existing)
                    ? existing
                    : (IReadOnlyList<FieldOption>)Array.Empty<FieldOption>();
                // Wave 2 Step 2.1 Task 10 (D34, carried forward from Task 9's review): this
                // was the 3rd hardcoded `== CustomFieldValueType.Select` BuildOptions gate
                // Task 9's pre-plan analysis flagged (FieldDefinitionBundleBuilder.Build and
                // UpdateCustomFieldCommandHandler's own twin-reconcile gate were converted by
                // Task 9; this one was left out-of-scope for that task's file list). Now
                // shares the same registry-driven SelectOptionsOwnership.OwnsOptions check.
                var desiredOptions = _registry.OwnsOptions(source.ValueType)
                    ? FieldDefinitionBundleBuilder.BuildOptions(
                        source.Options,
                        version.Id,
                        source.TenantId,
                        source.OptionsAr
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
                        options.Update(live);
                    }
                    else
                    {
                        toAdd.Add(desired);
                    }
                }

                // Surplus rows are marked Deactivated, NEVER soft-deleted via
                // DeleteRange -- FieldOption's (FieldVersionId, Key) unique
                // index has no HasFilter on any provider, so a soft-deleted
                // row would still occupy its key and the next repair-sync run
                // reintroducing that same key would throw a
                // DbUpdateException. See this command's own doc comment.
                var desiredKeys = desiredOptions
                    .Select(o => o.Key)
                    .ToHashSet(StringComparer.Ordinal);
                var surplus = existingOptions.Where(o => !desiredKeys.Contains(o.Key)).ToList();
                foreach (var deactivated in surplus)
                {
                    deactivated.Status = FieldOptionStatus.Deactivated;
                    options.Update(deactivated);
                }

                if (toAdd.Count > 0)
                {
                    await options.AddRangeAsync(toAdd, ct);
                }
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
                // Only counted as repaired AFTER a successful flush of the
                // whole batch -- never per-row, never optimistically before
                // the save, same convention BackfillEntityFieldValuesCommandHandler
                // uses for ValuesCreated.
                repaired += pending.Count;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Twin repair-sync batch of {Count} rows failed to persist -- recording every row in the batch as failed",
                    pending.Count
                );
                // Every row in the failed batch is recorded as a failure, not
                // just the one whose iteration happened to trigger the flush
                // -- same batch-level failure granularity
                // BackfillEntityFieldValuesCommandHandler's own doc comment
                // discloses as the trade for not doing per-row isolation at
                // this volume.
                foreach (var (source, _) in pending)
                {
                    failures.Add(new RepairFailureDetail(source.Id, ex.GetBaseException().Message));
                }
            }
            finally
            {
                // The scope (and its DbContext/change tracker) is disposed
                // when this method returns regardless of outcome -- a failed
                // batch's Modified-state entities die with it instead of
                // poisoning the next batch's flush.
                pending.Clear();
            }
        }

        foreach (var source in sourceFields)
        {
            ct.ThrowIfCancellationRequested();

            if (!twinsById.TryGetValue(source.Id, out var twin))
            {
                // No FieldDefinition twin exists yet for this live
                // CustomField -- Step 1.2's backfill (or Task 4's Create-time
                // dual-write) never ran for it. Not a failure: re-running the
                // definitions backfill closes the gap, and a subsequent run
                // of THIS command then picks it up.
                skippedNoTwin++;
                continue;
            }

            pending.Add((source, twin));

            if (pending.Count >= BatchSize)
            {
                await FlushBatchAsync();
            }
        }

        await FlushBatchAsync();

        return new RepairSyncResult(repaired, skippedNoTwin, failures);
    }
}
