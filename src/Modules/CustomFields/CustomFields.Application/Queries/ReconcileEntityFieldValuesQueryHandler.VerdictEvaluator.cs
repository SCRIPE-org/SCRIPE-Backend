using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.Queries;

/// <summary>
/// Encapsulates verdict computation and ReconciliationReport building
/// for <see cref="ReconcileEntityFieldValuesQueryHandler"/>.
/// </summary>
internal sealed class ReconciliationVerdictEvaluator
{
    public ReconciliationReport Evaluate(
        ReconcileEntityFieldValuesQuery request,
        int unfilteredSourceValueCount,
        int sourceValuesExcludedNoDefinitionTwin,
        IReadOnlyList<CustomFieldValue> filteredSource,
        IReadOnlyList<CustomFieldValue> sourceValues,
        IReadOnlyList<EntityFieldValue> targetValues,
        IReadOnlyDictionary<Guid, EntityFieldValue> targetById,
        ReconciliationComparisonResult comparison)
    {
        var nonNullRate = comparison.SelectWithNonBlankSource == 0
            ? 1.0
            : (double)comparison.SelectWithResolvedOptionId / comparison.SelectWithNonBlankSource;

        var filteredSourceIds = filteredSource.Select(v => v.Id).ToHashSet();
        var targetIds = targetById.Keys.ToHashSet();
        var sourceIdsMissingFromTarget = filteredSourceIds.Except(targetIds).ToList();
        var targetIdsMissingFromSource = targetIds.Except(filteredSourceIds).ToList();
        var rowSetParity = sourceIdsMissingFromTarget.Count == 0 && targetIdsMissingFromSource.Count == 0;

        var isScoped = request.EntityTypeKey is not null && request.TenantId is not null;

        var isEmpty = unfilteredSourceValueCount == 0
            || (request.TenantId is { } requestedTenantId
                && !sourceValues.Any(v => v.TenantId == requestedTenantId)
                && !targetValues.Any(v => v.TenantId == requestedTenantId));

        var blockingReasons = new List<string>();
        if (sourceIdsMissingFromTarget.Count > 0)
            blockingReasons.Add($"{sourceIdsMissingFromTarget.Count} source value(s) have no matching target row.");
        if (targetIdsMissingFromSource.Count > 0)
            blockingReasons.Add($"{targetIdsMissingFromSource.Count} target row(s) have no matching source value.");
        if (comparison.ScalarMismatches.Count > 0)
            blockingReasons.Add($"{comparison.ScalarMismatches.Count} scalar value mismatch(es).");
        if (sourceValuesExcludedNoDefinitionTwin > 0)
            blockingReasons.Add($"{sourceValuesExcludedNoDefinitionTwin} source value(s) have no definition twin.");
        if (comparison.JoinKeyMismatches.Count > 0)
            blockingReasons.Add($"{comparison.JoinKeyMismatches.Count} join-key mismatch(es).");
        if (comparison.LabelMismatches.Count > 0)
            blockingReasons.Add($"{comparison.LabelMismatches.Count} label round-trip mismatch(es).");
        if (comparison.MultiSelectChildLabelMismatches.Count > 0)
            blockingReasons.Add($"{comparison.MultiSelectChildLabelMismatches.Count} MultiSelect child-row label mismatch(es).");
        if (comparison.MultiSelectChildTenantMismatches.Count > 0)
            blockingReasons.Add($"{comparison.MultiSelectChildTenantMismatches.Count} MultiSelect child-row tenant mismatch(es).");

        var verdict =
            !isScoped ? DropReadinessVerdict.NotAssessable
            : isEmpty ? DropReadinessVerdict.NotAssessable
            : blockingReasons.Count > 0 ? DropReadinessVerdict.Blocked
            : DropReadinessVerdict.Clean;

        if (!isScoped)
            blockingReasons.Add("Report is not scoped to a single entity type and tenant; verdict is not assessable.");
        if (isEmpty)
            blockingReasons.Add("Scope contains no source values, or none scoped to the requested tenant specifically; verdict is not assessable.");

        return new ReconciliationReport(
            UnfilteredSourceValueCount: unfilteredSourceValueCount,
            SourceValuesExcludedNoDefinitionTwin: sourceValuesExcludedNoDefinitionTwin,
            FilteredSourceValueCount: filteredSource.Count,
            TargetValueCount: targetValues.Count,
            RowSetParity: rowSetParity,
            SelectValuesWithNonBlankSource: comparison.SelectWithNonBlankSource,
            SelectValuesWithResolvedOptionId: comparison.SelectWithResolvedOptionId,
            ValueOptionIdNonNullRate: nonNullRate,
            LabelRoundTripMismatches: comparison.LabelMismatches.Count,
            LabelRoundTripMismatchSourceIds: comparison.LabelMismatches,
            ScalarMismatches: comparison.ScalarMismatches.Count,
            ScalarMismatchSourceIds: comparison.ScalarMismatches,
            JoinKeyMismatches: comparison.JoinKeyMismatches.Count,
            JoinKeyMismatchSourceIds: comparison.JoinKeyMismatches,
            MultiSelectChildLabelMismatches: comparison.MultiSelectChildLabelMismatches.Count,
            MultiSelectChildLabelMismatchSourceIds: comparison.MultiSelectChildLabelMismatches,
            MultiSelectChildTenantMismatches: comparison.MultiSelectChildTenantMismatches.Count,
            MultiSelectChildTenantMismatchSourceIds: comparison.MultiSelectChildTenantMismatches,
            Verdict: verdict,
            BlockingReasons: blockingReasons);
    }
}
