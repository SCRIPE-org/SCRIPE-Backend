using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace CustomFields.Application.Queries;

/// <summary>
/// Wave 1 Step 1.3 reconciliation check (design spec §8, ruled in
/// reports/SCRIPE_CustomFields_Wave1_Step1.3_DualWrite_Pre_Plan_Analysis.md
/// §2, ruling D15). Read-only. Row-count parity against the filtered source
/// set is a hard pass/fail; ValueOptionId non-null rate is reported as a
/// measured baseline, not gated -- a non-zero, growing null rate is
/// architecturally expected under D14 (Options edits are not tracked into
/// FieldOption in this step). Label round-trip is compared with
/// StringComparer.Ordinal in C#, never as a SQL-level string comparison
/// (collation trap -- no UseCollation exists anywhere in this backend).
///
/// <see cref="IQuery{TResponse}"/> does NOT auto-wrap the response in
/// <see cref="Result{TValue}"/> the way <c>ICommand&lt;T&gt;</c> does -- the
/// wrapper is explicit in the generic parameter here, matching the sibling
/// <c>GetCustomFieldByIdQuery</c> in CustomFieldQueries.cs.
///
/// <para>
/// Wave 1 Step 1.4 (design spec, rulings D22/D23) extends this same report:
/// <paramref name="EntityTypeKey"/> is an optional scope so an operator can
/// ask "is entity type X safe to flip?" specifically instead of only ever
/// seeing the whole-table picture (D22's per-entity-type pre-flight check).
/// Omitted/null is byte-for-byte the pre-1.4 unfiltered behavior -- no
/// existing caller of this query is affected. The report itself also grew
/// a full Text/Number/Boolean/Date scalar-equality comparison (D23's
/// shadow-diff check), alongside (not replacing) the pre-existing
/// Select-label-only check.
/// </para>
///
/// <para>
/// Step 1.4 final-review fix round (Fix 4): <paramref name="TenantId"/> is an
/// optional additional scope, since the thing actually being gated by a cutover
/// flag is per-tenant -- a global (all-tenants) report proves nothing about any
/// one tenant's readiness. Omitted/null preserves the exact prior (global)
/// behavior; no existing caller is affected.
/// </para>
/// </summary>
public sealed record ReconcileEntityFieldValuesQuery(string? EntityTypeKey = null, Guid? TenantId = null)
    : IQuery<Result<ReconciliationReport>>;

/// <summary>
/// Result of comparing the old (CustomFieldValue) and new (EntityFieldValue)
/// value shapes. See ReconcileEntityFieldValuesQueryHandler for exactly how
/// each figure is computed.
/// </summary>
public sealed record ReconciliationReport(
    int UnfilteredSourceValueCount,
    int SourceValuesExcludedNoDefinitionTwin,
    int FilteredSourceValueCount,
    int TargetValueCount,
    bool RowCountParity,
    int SelectValuesWithNonBlankSource,
    int SelectValuesWithResolvedOptionId,
    double ValueOptionIdNonNullRate,
    int LabelRoundTripMismatches,
    IReadOnlyList<Guid> LabelRoundTripMismatchSourceIds,
    int ScalarMismatches,
    IReadOnlyList<Guid> ScalarMismatchSourceIds,
    int JoinKeyMismatches,
    IReadOnlyList<Guid> JoinKeyMismatchSourceIds);
