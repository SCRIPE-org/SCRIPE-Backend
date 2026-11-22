using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace CustomFields.Application.Commands;

/// <summary>
/// Wave 3.1 Task 6 (ruling R6, point 4). One-shot, re-runnable, SuperAdmin-only
/// data move for the Date value type's transition from a UTC timestamp
/// (<c>ValueDate</c>) to a true calendar date (<c>ValueDateOnly</c>).
///
/// This is a SEPARATE mechanism from Step 1.3's BackfillEntityFieldValuesCommand
/// -- that command copies CustomFieldValue rows into brand-new EntityFieldValue
/// rows; this one mutates the SAME existing row on BOTH tables in place,
/// converting Date values only. Deliberately NOT migration SQL (R6): it must be
/// paged (unlike every prior one-shot command in this module, which materializes
/// its whole source set up front -- D10's real row counts are still unconfirmed,
/// and Date residue volume is not bounded the way a small reference table is),
/// observable, and safely re-runnable if interrupted or run more than once
/// against an environment this session cannot reach.
///
/// Idempotent by construction: only rows where <c>ValueDate IS NOT NULL AND
/// ValueDateOnly IS NULL</c> are ever touched, so a row already converted (by
/// an earlier run, partial or complete) is never revisited -- calling this
/// command a second time against an already-fully-converged table finds
/// nothing to move and returns zero for both tables.
///
/// Until this command has run against a given environment,
/// DateValueTypeHandler.Project already reads ValueDateOnly with a live
/// fallback to a freshly-computed calendar date from ValueDate -- see that
/// method's own doc comment -- so no Date value is ever invisible in the UI
/// while waiting for an operator to run this command. Running it only makes
/// the persisted value match what was already being served, and drops the
/// per-request recomputation cost for that row from then on.
/// </summary>
public sealed record MoveDateValuesToDateOnlyCommand
    : ICommand<MoveDateValuesToDateOnlyResult>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "CustomFields.Enabled";
    public string[] CachePrefixesToInvalidate => ["CustomFields:"];
}

/// <summary>
/// Summary of one date-value-move run, reported separately per table since
/// they are two independent passes (CustomFieldValue is the old/live-read
/// shape everywhere -- read cutover is off in every environment -- and
/// EntityFieldValue is the new shape Step 1.3's dual-write already populates).
/// A row counted as "moved" was successfully persisted with ValueDateOnly
/// set; a row counted as "failed" was attempted and its batch's
/// SaveChangesAsync threw -- it stays untouched (ValueDateOnly still null)
/// and is picked up again by the NEXT run of this command (not retried
/// within the same run -- see MoveDateValuesToDateOnlyCommandHandler's own
/// doc comment for why retrying within one run is deliberately not done).
/// </summary>
public sealed record MoveDateValuesToDateOnlyResult(
    int CustomFieldValueRowsMoved,
    int CustomFieldValueRowsFailed,
    IReadOnlyList<DateValueMoveFailureDetail> CustomFieldValueFailures,
    int EntityFieldValueRowsMoved,
    int EntityFieldValueRowsFailed,
    IReadOnlyList<DateValueMoveFailureDetail> EntityFieldValueFailures
);

/// <summary>
/// One row (on either table) that failed to move in this run. "Log every
/// unmatched value; drop nothing" (design spec §4.1) applied to this move: a
/// failure here never aborts the run for other rows or the other table (see
/// the handler's per-batch try/catch) and is always surfaced here, never
/// silently swallowed. The row's ValueDate residue is left exactly as it was
/// -- nothing here can lose data, only fail to move it forward yet.
/// </summary>
public sealed record DateValueMoveFailureDetail(Guid RowId, Guid? TenantId, string ErrorMessage);
