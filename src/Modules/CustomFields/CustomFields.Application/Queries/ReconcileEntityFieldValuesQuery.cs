using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;

namespace CustomFields.Application.Queries;

/// <summary>
/// Wave 1 Step 1.3 reconciliation check (design spec §8, ruled in
/// reports/SCRIPE_CustomFields_Wave1_Step1.3_DualWrite_Pre_Plan_Analysis.md
/// §2, ruling D15). Read-only. Row-set parity (full id-set equality between the
/// filtered source rows and the target rows, not just equal counts -- see
/// <see cref="ReconciliationReport.RowSetParity"/>'s own history, renamed in
/// fix round 2 from RowCountParity) is a hard pass/fail; ValueOptionId
/// non-null rate is reported as a measured baseline, not gated -- a non-zero,
/// growing null rate is architecturally expected under D14 (Options edits are
/// not tracked into FieldOption in this step). Label round-trip is compared
/// with StringComparer.Ordinal in C#, never as a SQL-level string comparison
/// (collation trap -- no UseCollation exists anywhere in this backend). As of
/// fix round 3 (R3), label round-trip mismatches DO gate the drop-readiness
/// verdict below (Step 1.5 Part B drops CustomField.Options; label round-trip
/// is the evidence those options' text survived) -- the non-null rate does
/// not (ruling D15 -- see the handler for the full reasoning on both).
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
///
/// <para>
/// Wave 3.1 Task 9 (ruling R4, closing two gaps Wave 3.1 Tasks 6/7/8 flagged in
/// their own reports): the scalar-equality shadow-diff described above widens
/// from 4 columns to all 7 (adding <c>ValueDateOnly</c>, <c>ValueTimeZoneId</c>,
/// <c>ValueLongText</c> -- Wave 3.1's new columns, R6/R7/R8), and the report
/// gains a second axis entirely: MultiSelect's child rows
/// (<c>EntityFieldValueOption</c>, Wave 3.1 Task 3/8, R1/R5) were invisible to
/// every prior check, which compared parent rows only. See the handler for the
/// full reasoning on both.
/// </para>
/// </summary>
public sealed record ReconcileEntityFieldValuesQuery(
    string? EntityTypeKey = null,
    Guid? TenantId = null
) : IQuery<Result<ReconciliationReport>>;

/// <summary>
/// Whether the scope this report covers is safe to advance toward dropping the
/// legacy columns. Deliberately three-valued: a two-valued bool would report
/// green on an unscoped or empty report, and a green verdict is read as
/// permission to run an irreversible destructive migration.
/// </summary>
public enum DropReadinessVerdict
{
    /// <summary>The report's scope is too broad or too empty for the verdict to mean anything. Never treat as green.</summary>
    NotAssessable = 0,

    /// <summary>At least one drop-readiness condition failed. See BlockingReasons.</summary>
    Blocked = 1,

    /// <summary>Every condition passed, on a scope that is both narrowed and non-empty.</summary>
    Clean = 2,
}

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
    // Renamed from RowCountParity in fix round 2: the check itself became a full
    // id-SET equality between the filtered source rows and the target rows (fix
    // round 1, C1), not a comparison of counts -- the old name contradicted its
    // own payload (e.g. Filtered=2 | Target=2 | RowCountParity=False was a
    // legitimate, correct result under the new check, but read as a
    // contradiction under the old name). A strict tightening, not a behavior
    // change for any genuinely-clean scope: Id is the primary key on both
    // tables, so moving from the old (cardinality) check to the new (set)
    // check can only turn a prior `true` into `false`, never the reverse.
    bool RowSetParity,
    int SelectValuesWithNonBlankSource,
    int SelectValuesWithResolvedOptionId,
    double ValueOptionIdNonNullRate,
    int LabelRoundTripMismatches,
    IReadOnlyList<Guid> LabelRoundTripMismatchSourceIds,
    int ScalarMismatches,
    IReadOnlyList<Guid> ScalarMismatchSourceIds,
    int JoinKeyMismatches,
    IReadOnlyList<Guid> JoinKeyMismatchSourceIds,
    // Wave 3.1 Task 9 (ruling R4): MultiSelect's child rows
    // (EntityFieldValueOption) are the truth for a MultiSelect value (R5) --
    // the parent row's ValueText is only the parity carrier. This is the
    // ordered label sequence the child rows resolve to (via the same
    // FieldOption.LabelEn lookup the pre-existing Select label check already
    // uses) compared against the source CustomFieldValue.ValueText, split on
    // R5's delimiter. A mismatch here means the parent-row checks above
    // (RowSetParity, ScalarMismatches) can be perfectly green while a
    // MultiSelect value actually lost, gained, or reordered a selection in the
    // dual-write -- exactly the false-green gap Task 8's report flagged.
    int MultiSelectChildLabelMismatches,
    IReadOnlyList<Guid> MultiSelectChildLabelMismatchSourceIds,
    // Wave 3.1 Task 9 (ruling R4, closing the gap R1 names): every
    // EntityFieldValueOption.TenantId must mirror its parent EntityFieldValue's
    // TenantId exactly -- BaseDbContext.ApplyTenantFilters finds its filter
    // target by reflection on a property literally named "TenantId", so a
    // drifted child TenantId is a silent cross-tenant visibility bug (the
    // option becomes invisible while its parent is visible, or vice versa),
    // not merely stale data. Reported as its own category, separate from the
    // label check above, because the two are orthogonal failure classes (a
    // label mismatch says the SET of selections drifted; a tenant mismatch
    // says a correctly-selected option is invisible to the wrong tenant scope)
    // and an operator needs to know which one they're looking at.
    int MultiSelectChildTenantMismatches,
    IReadOnlyList<Guid> MultiSelectChildTenantMismatchSourceIds,
    // Wave 1 Step 1.3 closure (Task 4): the interpretation layer over the gated
    // conditions above (seven as of Wave 3.1 Task 9: RowSetParity,
    // ScalarMismatches, SourceValuesExcludedNoDefinitionTwin, JoinKeyMismatches,
    // LabelRoundTripMismatches, MultiSelectChildLabelMismatches, and
    // MultiSelectChildTenantMismatches -- ValueOptionIdNonNullRate deliberately
    // stays ungated, ruling D15). Clean is a statement about THIS SCOPE ONLY --
    // it is never a system-wide green light, and an unscoped or empty report can
    // never produce it (see DropReadinessVerdict's own doc comment and R3 in
    // reports/SCRIPE_CustomFields_Wave1_Closure_Feasibility_Ruling.md).
    DropReadinessVerdict Verdict,
    IReadOnlyList<string> BlockingReasons
);
