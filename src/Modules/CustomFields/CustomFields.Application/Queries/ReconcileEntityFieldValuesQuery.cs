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
/// </summary>
public sealed record ReconcileEntityFieldValuesQuery : IQuery<Result<ReconciliationReport>>;

/// <summary>
/// Result of comparing the old (CustomFieldValue) and new (EntityFieldValue)
/// value shapes. See ReconcileEntityFieldValuesQueryHandler for exactly how
/// each figure is computed.
/// </summary>
public sealed record ReconciliationReport(
    int FilteredSourceValueCount,
    int TargetValueCount,
    bool RowCountParity,
    int SelectValuesWithNonBlankSource,
    int SelectValuesWithResolvedOptionId,
    double ValueOptionIdNonNullRate,
    int LabelRoundTripMismatches,
    IReadOnlyList<Guid> LabelRoundTripMismatchSourceIds);
