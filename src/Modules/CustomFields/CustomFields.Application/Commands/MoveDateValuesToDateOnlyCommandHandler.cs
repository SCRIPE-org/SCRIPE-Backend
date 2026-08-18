using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for MoveDateValuesToDateOnlyCommand. See the command's own doc
/// comment for why this is a separate, paged mechanism from Step 1.3's
/// BackfillEntityFieldValuesCommand, and reports/SCRIPE_CustomFields_Wave3.1_TierA_Pre_Plan_Analysis.md
/// ruling R6 for the full reasoning this handler implements.
///
/// THE CONVERSION RULE (stated once, applied identically on both tables):
/// <c>DateOnly.FromDateTime(row.ValueDate.Value)</c> -- take the stored UTC
/// instant's Year/Month/Day components directly, with NO timezone
/// conversion. This is deliberate, not an oversight: DateValueTypeHandler's
/// Validate has always stamped DateTimeKind.Utc onto every Date value before
/// it reaches the database (Wave 2 Step 2.1, unchanged by this task), so the
/// calendar date the ORIGINAL writer intended is exactly the Y/M/D already
/// sitting in ValueDate -- "the calendar day in UTC" is the chosen rule.
/// There is no per-value timezone recorded on a Date row (that is
/// DateTime's ValueTimeZoneId, a different type), so this is a genuine
/// judgment call with real data consequences, not a derivable fact -- R6
/// names it explicitly and this comment pins it.
///
/// Doing this conversion in C#, against the value EF Core already
/// materialized, is what makes the three-provider concern R6 raises about
/// raw SQL casts a non-issue here: R6 notes that PostgreSql's bare
/// <c>value_date::date</c> resolves against the SESSION's TimeZone setting
/// (which nothing in this repo pins) and can silently shift the day, while
/// SqlServer's <c>CAST(... AS date)</c> and Oracle's <c>TRUNC(...)</c>
/// involve no such ambiguity -- three different SQL idioms would be needed
/// to get the SAME "UTC calendar day" answer on all three providers. This
/// handler needs none of that: DateOnly.FromDateTime never invokes
/// ToLocalTime/ToUniversalTime, so it reads the same Y/M/D regardless of
/// which provider produced the DateTime or what timezone the app process
/// itself is running in. One code path, three providers, identical result --
/// and identical to DateValueTypeHandler.Project's own read-side fallback
/// (same rule, stated in that method's doc comment), so a value read via the
/// transition-window fallback today and the same value read after this
/// command has run are byte-identical.
///
/// PAGING (the new requirement versus this module's prior one-shot commands,
/// per R6): BackfillEntityFieldValuesCommandHandler and
/// RepairFieldDefinitionTwinsCommandHandler both materialize their entire
/// source set into memory up front, batching only the WRITE side. Date
/// residue volume is not bounded the way those handlers' definition-count-
/// sized reference data is -- D10's real row counts are still unconfirmed --
/// so this handler pages the READ side too: each iteration queries at most
/// BatchSize rows, mutates them, and saves, all inside ONE freshly-resolved
/// DI scope (same fresh-scope-per-batch reasoning as those two handlers'
/// own doc comments -- EF Core does not revert entity state on a failed
/// SaveChangesAsync, so a single shared context across the whole run would
/// leave a failed batch's Modified-state rows permanently stuck, poisoning
/// every subsequent flush). The loop re-queries from scratch every
/// iteration (NOT an OFFSET/Skip-based page cursor) precisely because the
/// WHERE clause's own matching set shrinks as rows are converted -- an
/// OFFSET-based page 2 would silently skip whatever page 1 just removed
/// from the matching set. Requerying the same (shrinking) WHERE clause is
/// the safe way to page while mutating the very rows being paged over.
///
/// TERMINATION / RE-RUNNABILITY: a row leaves the matching set one of two
/// ways -- a successful save sets its ValueDateOnly (removing it via the
/// "ValueDateOnly IS NULL" clause), or a failed batch adds its ids to this
/// RUN's own in-memory failedIds set (removed via an explicit exclusion
/// clause instead). Either way each batch strictly shrinks the remaining
/// candidate set by up to BatchSize rows, so the loop is guaranteed to
/// terminate -- without the failedIds exclusion, a batch that fails for a
/// reason unrelated to any single row's data (e.g. a transient connection
/// drop) would be re-selected identically on the very next iteration and
/// loop forever. failedIds is scoped to ONE run only, by design: it is not
/// persisted, so a row that failed this run is picked up again by the NEXT
/// run of this command (re-runnable, per the command's own requirement) --
/// this handler deliberately does not retry a failed batch within the same
/// run, matching BackfillEntityFieldValuesCommandHandler's own "coarser,
/// batch-level failure granularity" trade-off.
///
/// SCOPE OF THE "IS THIS A DATE ROW" CHECK: both value tables' ValueDate
/// column is shared with DateTime (Task 7 gives DateTime the SAME column,
/// per R6 point 3 -- "ValueDate ... becomes DateTime's column"). Filtering
/// only on "ValueDate IS NOT NULL AND ValueDateOnly IS NULL" would therefore
/// NOT be safe to ship once DateTime exists: a DateTime row's ValueDate is
/// always populated and its ValueDateOnly is always null (DateTime never
/// writes that column), so it would match forever and this handler would
/// silently stamp a bogus calendar date onto every DateTime value it can
/// see, on every future run. This handler closes that gap up front by
/// resolving the set of CustomField/FieldVersion ids whose OWN ValueType is
/// Date and restricting every batch query to rows under one of those ids --
/// scoping by the version-stamped ValueType, the same convention R4 already
/// establishes for MultiSelect reconciliation ("for each target row whose
/// version-stamped ValueType is..."). CustomField.ValueType is immutable
/// after creation (UpdateCustomFieldCommandHandler never assigns it), so
/// "currently Date-typed" and "was always Date-typed for this definition's
/// entire lifetime" are the same set -- there is no window where a
/// definition's id could leave or re-enter this filter.
/// </summary>
public sealed class MoveDateValuesToDateOnlyCommandHandler
    : IRequestHandler<MoveDateValuesToDateOnlyCommand, Result<MoveDateValuesToDateOnlyResult>>
{
    private const int BatchSize = 500;

    private readonly ICustomFieldRepository _customFields;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly ICurrentUser _currentUser;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MoveDateValuesToDateOnlyCommandHandler> _logger;
    private readonly ILocalizer _l;

    public MoveDateValuesToDateOnlyCommandHandler(
        ICustomFieldRepository customFields,
        IFieldVersionRepository fieldVersions,
        ICurrentUser currentUser,
        IServiceScopeFactory scopeFactory,
        ILogger<MoveDateValuesToDateOnlyCommandHandler> logger,
        ILocalizer localizer)
    {
        _customFields = customFields;
        _fieldVersions = fieldVersions;
        _currentUser = currentUser;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _l = localizer;
    }

    public async Task<Result<MoveDateValuesToDateOnlyResult>> Handle(
        MoveDateValuesToDateOnlyCommand request, CancellationToken ct)
    {
        // Defense in depth: the endpoint is [PermissionRequired] + [AdminOnly],
        // but a dangerous one-shot data operation re-checks server-side
        // authority in the handler too -- same idiom every prior one-shot ops
        // command in this module uses.
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.backfill.forbiddenNotSuperAdmin"]);
        }

        // Small, bounded reference-data reads (definition/version COUNT, not
        // value ROW count) -- safe to load in full up front, same convention
        // BackfillEntityFieldValuesCommandHandler/RepairFieldDefinitionTwinsCommandHandler
        // already use for their own definition/version/option lookups. Only
        // the two VALUE tables below are paged.
        var dateDefinitionIds = (await _customFields.GetAllLiveIgnoringTenantAsync(ct))
            .Where(f => f.ValueType == CustomFieldValueType.Date)
            .Select(f => f.Id)
            .ToHashSet();

        // GetByDefinitionIdsAsync returns every FieldVersion (any status) for
        // these definitions -- an EntityFieldValue's FieldVersionId anchors
        // to whichever version was live when the value was captured, which
        // may not be the CURRENT Published version, so Draft/Deprecated/
        // Archived versions must be included too, unlike the
        // Published-only filter Backfill/Repair apply for THEIR purposes.
        // The explicit ValueType filter below is belt-and-suspenders (see
        // this class's own doc comment: ValueType is immutable, so this can
        // never actually disagree with dateDefinitionIds) but costs nothing
        // and matches this module's existing defensive style.
        var dateVersionIds = (await _fieldVersions.GetByDefinitionIdsAsync(dateDefinitionIds, ct))
            .Where(v => v.ValueType == CustomFieldValueType.Date)
            .Select(v => v.Id)
            .ToHashSet();

        var (customFieldValueMoved, customFieldValueFailures) =
            await MoveCustomFieldValueRowsAsync(dateDefinitionIds, ct);
        var (entityFieldValueMoved, entityFieldValueFailures) =
            await MoveEntityFieldValueRowsAsync(dateVersionIds, ct);

        return new MoveDateValuesToDateOnlyResult(
            customFieldValueMoved,
            customFieldValueFailures.Count,
            customFieldValueFailures,
            entityFieldValueMoved,
            entityFieldValueFailures.Count,
            entityFieldValueFailures);
    }

    private async Task<(int Moved, List<DateValueMoveFailureDetail> Failures)> MoveCustomFieldValueRowsAsync(
        HashSet<Guid> dateDefinitionIds, CancellationToken ct)
    {
        var moved = 0;
        var failures = new List<DateValueMoveFailureDetail>();

        if (dateDefinitionIds.Count == 0)
        {
            return (moved, failures);
        }

        // Scoped to THIS table's pass only -- see this class's own doc
        // comment (TERMINATION / RE-RUNNABILITY) for why this must be
        // excluded-from-requery rather than retried.
        var failedIds = new HashSet<Guid>();

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            // Fresh DI scope per BATCH, for BOTH the read and the write --
            // see this class's own doc comment (PAGING) for why the read
            // side must be paged here unlike this module's other one-shot
            // commands, and why a single shared context across the whole
            // run is unsafe.
            using var scope = _scopeFactory.CreateScope();
            var values = scope.ServiceProvider.GetRequiredService<ICustomFieldValueRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<ICustomFieldsUnitOfWork>();

            var batch = await values.AsQueryableIgnoreFilters()
                .Where(v => dateDefinitionIds.Contains(v.CustomFieldId)
                    && v.ValueDate != null
                    && v.ValueDateOnly == null
                    && !failedIds.Contains(v.Id))
                .OrderBy(v => v.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0)
            {
                break;
            }

            foreach (var row in batch)
            {
                // ValueDate residue is left exactly as it is (R6: "do not
                // clear it") -- only ValueDateOnly is set here.
                row.ValueDateOnly = DateOnly.FromDateTime(row.ValueDate!.Value);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
                // Only counted as moved AFTER a successful flush of the
                // whole batch -- never per-row, never optimistically before
                // the save, same convention this module's other one-shot
                // commands use.
                moved += batch.Count;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Date-value move batch of {Count} CustomFieldValue rows failed to persist -- recording every row in the batch as failed",
                    batch.Count);
                // Every row in the failed batch is recorded (not just the
                // one whose iteration triggered the flush) -- same
                // batch-level failure granularity this module's other
                // one-shot commands already use. Also excluded from every
                // later query THIS run so the loop makes forward progress
                // instead of re-selecting the same failing rows forever.
                foreach (var row in batch)
                {
                    failures.Add(new DateValueMoveFailureDetail(row.Id, row.TenantId, ex.GetBaseException().Message));
                    failedIds.Add(row.Id);
                }
            }
        }

        return (moved, failures);
    }

    private async Task<(int Moved, List<DateValueMoveFailureDetail> Failures)> MoveEntityFieldValueRowsAsync(
        HashSet<Guid> dateVersionIds, CancellationToken ct)
    {
        var moved = 0;
        var failures = new List<DateValueMoveFailureDetail>();

        if (dateVersionIds.Count == 0)
        {
            return (moved, failures);
        }

        var failedIds = new HashSet<Guid>();

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            using var scope = _scopeFactory.CreateScope();
            var values = scope.ServiceProvider.GetRequiredService<IEntityFieldValueRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<ICustomFieldsUnitOfWork>();

            var batch = await values.AsQueryableIgnoreFilters()
                .Where(v => dateVersionIds.Contains(v.FieldVersionId)
                    && v.ValueDate != null
                    && v.ValueDateOnly == null
                    && !failedIds.Contains(v.Id))
                .OrderBy(v => v.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0)
            {
                break;
            }

            foreach (var row in batch)
            {
                row.ValueDateOnly = DateOnly.FromDateTime(row.ValueDate!.Value);
            }

            try
            {
                await unitOfWork.SaveChangesAsync(ct);
                moved += batch.Count;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Date-value move batch of {Count} EntityFieldValue rows failed to persist -- recording every row in the batch as failed",
                    batch.Count);
                foreach (var row in batch)
                {
                    failures.Add(new DateValueMoveFailureDetail(row.Id, row.TenantId, ex.GetBaseException().Message));
                    failedIds.Add(row.Id);
                }
            }
        }

        return (moved, failures);
    }
}
