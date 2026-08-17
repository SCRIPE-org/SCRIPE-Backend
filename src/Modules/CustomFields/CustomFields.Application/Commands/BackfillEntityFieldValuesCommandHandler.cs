using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for BackfillEntityFieldValuesCommand. See the command's own doc
/// comment and reports/SCRIPE_CustomFields_Wave1_Step1.3_DualWrite_Pre_Plan_Analysis.md
/// §2 (ruling D16) for the full reasoning behind this being a SEPARATE
/// mechanism from Task 5's live dual-write: real value volume (definitions
/// x host records, no quota anywhere on CustomFieldValue row count) can be
/// 2-3 orders of magnitude larger than Step 1.2's definitions-only volume.
///
/// Batching (Fix Round 1): one fresh DI scope (and therefore one fresh
/// DbContext/transaction) per BATCH of up to 500 rows -- deliberately
/// neither of the two extremes. NOT Step 1.2's per-row DI-scope idiom
/// (BackfillFieldDefinitionsCommandHandler), which would mean a separate
/// transaction (and a separate DB connection) per value row, too costly at
/// real value volume. NOT a single shared DbContext for the whole run
/// either: EF Core does not revert entity state on a failed
/// SaveChangesAsync, so a single shared context would leave a failed
/// batch's rows permanently stuck in Added state, poisoning every
/// subsequent flush for the rest of the run -- a real, previously-found
/// defect in this handler's first draft (a concurrent live dual-write
/// racing this backfill's stale id-existence snapshot on the same
/// EntityFieldValue.Id is a realistic trigger: Task 5's
/// SaveEntityCustomFieldValuesCommandHandler mints that same id for a
/// brand-new EntityFieldValue row too, so a PK collision here is not just
/// theoretical). A fresh scope per batch confines a failed batch's
/// poisoned tracker to that one scope, discarded when it's disposed -- the
/// next batch always starts from a completely clean DbContext. See
/// FlushBatchAsync's own doc comment below.
///
/// Idempotent by construction: EntityFieldValue.Id is the source
/// CustomFieldValue.Id reused verbatim (same convention as Step 1.2's
/// FieldDefinition.Id = CustomField.Id), so a re-run's only idempotency
/// check is a single id-existence lookup.
///
/// D12 applies here identically to Task 5's live dual-write: for Select
/// values, both ValueText and ValueOptionId are written, so an unmatched
/// label never loses data.
/// </summary>
public sealed class BackfillEntityFieldValuesCommandHandler
    : IRequestHandler<BackfillEntityFieldValuesCommand, Result<BackfillEntityFieldValuesResult>>
{
    private const int BatchSize = 500;

    private readonly ICustomFieldValueRepository _customFieldValues;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IEntityFieldValueRepository _entityFieldValues;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ICurrentUser _currentUser;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<BackfillEntityFieldValuesCommandHandler> _logger;
    private readonly ILocalizer _l;

    public BackfillEntityFieldValuesCommandHandler(
        ICustomFieldValueRepository customFieldValues,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IEntityFieldValueRepository entityFieldValues,
        IValueTypeHandlerRegistry registry,
        ICurrentUser currentUser,
        IServiceScopeFactory scopeFactory,
        ILogger<BackfillEntityFieldValuesCommandHandler> logger,
        ILocalizer localizer)
    {
        _customFieldValues = customFieldValues;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _entityFieldValues = entityFieldValues;
        _registry = registry;
        _currentUser = currentUser;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result<BackfillEntityFieldValuesResult>> Handle(
        BackfillEntityFieldValuesCommand request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is [PermissionRequired] + [AdminOnly],
        // but a dangerous one-shot data operation re-checks server-side
        // authority in the handler too -- same idiom
        // BackfillFieldDefinitionsCommandHandler uses.
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.backfill.forbiddenNotSuperAdmin"]);
        }

        // Cross-tenant historical read: AsNoTrackingIgnoreFilters() (Repository.cs)
        // is DbSet.IgnoreQueryFilters().Where(e => !e.IsDeleted).AsNoTracking() --
        // IgnoreQueryFilters() bypasses the TENANT global filter only (needed here
        // for the cross-tenant read), while the !IsDeleted exclusion is its own
        // explicit LINQ .Where clause, not a global filter, so it is NOT removed by
        // IgnoreQueryFilters(). Soft-deleted CustomFieldValue rows are therefore
        // correctly excluded from this backfill read, same as everywhere else in the
        // codebase. ICustomFieldValueRepository has no dedicated "live only" bulk
        // reader the way IFieldDefinitionRepository does not either at this
        // layer -- same base-interface-method pattern
        // BackfillFieldDefinitionsCommandHandler used before Step 1.2 added
        // ICustomFieldRepository.GetAllLiveIgnoringTenantAsync.
        var sourceValues = await _customFieldValues.AsNoTrackingIgnoreFilters().ToListAsync(ct);

        var definitionIds = (await _fieldDefinitions.GetAllIdsIgnoringTenantAsync(ct)).ToHashSet();

        // GetByDefinitionIdsAsync returns every non-deleted FieldVersion for
        // these definitions across ALL Status values (Draft/Published/
        // Deprecated/Archived), not just the current one -- a bare
        // .ToDictionary(v => v.FieldDefinitionId) would throw
        // ArgumentException the instant any definition has 2+ FieldVersion
        // rows, which would abort this entire one-shot run (not just one
        // row) since this lookup runs once before the per-row loop even
        // starts. Nothing in this task's own scope can produce that yet
        // (Step 1.2's backfill and Task 4's Create-handler each mint exactly
        // one bundle), but the schema is explicitly built for it -- filter
        // to Published and pick the latest by VersionNumber, same defensive
        // shape SaveEntityCustomFieldValuesCommandHandler already uses for
        // this exact lookup.
        var versionsByDefinitionId = (await _fieldVersions
                .GetByDefinitionIdsAsync(definitionIds, ct))
            .Where(v => v.Status == FieldVersionStatus.Published)
            .GroupBy(v => v.FieldDefinitionId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.VersionNumber).First());

        var optionsByVersionId = (await _fieldOptions
                .GetByVersionIdsAsync(versionsByDefinitionId.Values.Select(v => v.Id).ToList(), ct))
            .GroupBy(o => o.FieldVersionId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<FieldOption>)g.ToList());

        var alreadyMigrated = (await _entityFieldValues.GetAllIdsIgnoringTenantAsync(ct)).ToHashSet();

        var created = 0;
        var skippedMigrated = 0;
        var skippedNoTwin = 0;
        var failures = new List<BackfillValueFailureDetail>();

        // D16 Fix Round 1: one fresh DI scope per BATCH (not per row -- that
        // would be Step 1.2's idiom, too costly at real value volume; not a
        // single shared context for the whole run either -- see this
        // class's own doc comment for why that first draft was wrong). The
        // pending list accumulates up to BatchSize (source, target) pairs;
        // FlushBatchAsync resolves a brand-new scope, adds every pending
        // target through it, and commits (or fails) the whole batch as one
        // unit against that scope's own DbContext.
        var pending = new List<(CustomFieldValue Source, EntityFieldValue Target)>(BatchSize);

        async Task FlushBatchAsync()
        {
            if (pending.Count == 0)
            {
                return;
            }

            using var scope = _scopeFactory.CreateScope();
            var entityFieldValues = scope.ServiceProvider.GetRequiredService<IEntityFieldValueRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<ICustomFieldsUnitOfWork>();

            foreach (var (_, target) in pending)
            {
                await entityFieldValues.AddAsync(target, ct);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
                // Only counted as created AFTER a successful flush of the
                // whole batch -- never per-row, never optimistically before
                // the save, so ValuesCreated always reflects what actually
                // persisted.
                created += pending.Count;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Value backfill batch of {Count} rows failed to persist -- recording every row in the batch as failed",
                    pending.Count);
                // Every row in the failed batch is recorded as a failure
                // (not just the one whose iteration happened to trigger the
                // flush) -- this is what actually delivers the coarser,
                // batch-level failure granularity D16 discloses as the
                // trade for not doing per-row isolation at this volume.
                foreach (var (source, _) in pending)
                {
                    failures.Add(new BackfillValueFailureDetail(
                        source.Id, source.TenantId, source.EntityTypeKey, source.CustomFieldId, ex.GetBaseException().Message));
                }
            }
            finally
            {
                // The scope (and its DbContext/change tracker) is disposed
                // when this method returns regardless of outcome -- a
                // failed batch's Added-state entities die with it instead
                // of poisoning the next batch's flush.
                pending.Clear();
            }
        }

        foreach (var source in sourceValues)
        {
            ct.ThrowIfCancellationRequested();

            if (alreadyMigrated.Contains(source.Id))
            {
                skippedMigrated++;
                continue;
            }

            if (!versionsByDefinitionId.TryGetValue(source.CustomFieldId, out var version))
            {
                // No FieldDefinition/FieldVersion twin exists for this
                // value's owning CustomField -- the owning definition was
                // never backfilled by Step 1.2 (soft-deleted at that time)
                // or was created after Step 1.2's backfill and before Task
                // 4 shipped. Not a failure: re-running the Step 1.2
                // backfill command closes the definition-side gap, and a
                // subsequent run of THIS command then picks the value up.
                skippedNoTwin++;
                continue;
            }

            var efv = new EntityFieldValue
            {
                Id = source.Id,
                TenantId = source.TenantId,
                EntityTypeKey = source.EntityTypeKey,
                OwnerEntityId = source.OwnerEntityId,
                FieldDefinitionId = source.CustomFieldId,
                FieldVersionId = version.Id,
                ConcurrencyStamp = Guid.NewGuid(),
            };

            // Wave 2 Step 2.1 Task 10 (D34): registry-driven Options-ownership check
            // (SelectOptionsOwnership.OwnsOptions, the same helper Task 9 established
            // for FieldDefinitionBundleBuilder/UpdateCustomFieldCommandHandler) replaces
            // this handler's own hardcoded `version.ValueType == CustomFieldValueType.Select`
            // comparison -- a future options-bearing type only needs OwnsOptions' own
            // type-check extended in ValueTypes/SelectOptionsOwnership.cs, not this file.
            if (_registry.OwnsOptions(version.ValueType) && source.ValueText is not null)
            {
                // D12: write BOTH ValueText and ValueOptionId.
                efv.ValueText = source.ValueText;
                if (optionsByVersionId.TryGetValue(version.Id, out var candidateOptions))
                {
                    // Duplicate LabelEn across two options of the same version is
                    // legal (positional keys, not label-derived) -- ordering by
                    // SortOrder before FirstOrDefault makes the match deterministic
                    // (lowest SortOrder / display order wins), same tie-break
                    // SaveEntityCustomFieldValuesCommandHandler's own dual-write uses
                    // for this exact lookup, instead of depending on
                    // GetByVersionIdsAsync's unspecified row order. Status filter is
                    // required, not incidental: UpdateCustomFieldCommandHandler and
                    // RepairFieldDefinitionTwinsCommandHandler both leave superseded
                    // FieldOption rows in place as Deactivated rather than deleting
                    // them, so an unfiltered label match could resolve to a
                    // Deactivated twin of the same label.
                    efv.ValueOptionId = candidateOptions
                        .Where(o => o.Status == FieldOptionStatus.Active)
                        .OrderBy(o => o.SortOrder)
                        .FirstOrDefault(o => string.Equals(o.LabelEn, source.ValueText, StringComparison.Ordinal))
                        ?.Id;
                }
            }
            else
            {
                efv.ValueText = source.ValueText;
                efv.ValueNumber = source.ValueNumber;
                efv.ValueBoolean = source.ValueBoolean;
                efv.ValueDate = source.ValueDate;
            }

            pending.Add((source, efv));

            if (pending.Count >= BatchSize)
            {
                await FlushBatchAsync();
            }
        }

        await FlushBatchAsync();

        return new BackfillEntityFieldValuesResult(
            SourceValuesScanned: sourceValues.Count,
            ValuesCreated: created,
            ValuesSkippedAlreadyMigrated: skippedMigrated,
            ValuesSkippedNoDefinitionTwin: skippedNoTwin,
            ValuesFailed: failures.Count,
            Failures: failures);
    }
}
