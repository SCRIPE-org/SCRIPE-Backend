using AstraFlow.Mediator;
using Core.Application.Common;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for ReconcileEntityFieldValuesQuery -- Wave 1 Step 1.3 (design
/// spec §8, ruling D15), extended in Wave 1 Step 1.4 (rulings D22/D23) with
/// an optional per-entity-type scope and a full Text/Number/Boolean/Date
/// scalar-equality comparison. Read-only comparison of CustomFieldValue (old
/// shape) against EntityFieldValue (new shape).
///
/// <para>
/// FieldVersionNavigation ambiguity (task brief's own flagged design
/// question): AsNoTrackingIgnoreFilters() does NOT eager-load navigation
/// properties -- confirmed by reading the base Repository&lt;TEntity,TId&gt;
/// implementation (Core.Infrastructure/Persistence/Repository.cs), which
/// returns a plain <c>DbSet.IgnoreQueryFilters().Where(...).AsNoTracking()</c>
/// with no <c>.Include</c> anywhere. Rather than bolt a fragile,
/// single-purpose <c>.Include(v => v.FieldVersionNavigation)</c> bulk-read
/// method onto IEntityFieldValueRepository, this handler resolves each
/// target row's ValueType from a bulk-loaded FieldVersion lookup keyed by
/// FieldVersionId -- the exact version id stamped on that row, not
/// whichever version currently happens to be Published for its owning
/// definition, since a Published field version remains interpretable for
/// historical values even after a newer version supersedes it (see
/// FieldVersionStatus's own doc comment). IFieldVersionRepository is not
/// part of Task 7's originally listed "Consumes" set, but is exactly the
/// brief's own suggested resolution for this ambiguity ("a bulk-loaded
/// FieldVersion.ValueType lookup by FieldVersionId, reusing Task 2's
/// GetByDefinitionIdsAsync-style bulk pattern").
/// </para>
/// </summary>
public sealed class ReconcileEntityFieldValuesQueryHandler
    : IRequestHandler<ReconcileEntityFieldValuesQuery, Result<ReconciliationReport>>
{
    private readonly ICustomFieldValueRepository _customFieldValues;
    private readonly IEntityFieldValueRepository _entityFieldValues;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IFieldVersionRepository _fieldVersions;

    public ReconcileEntityFieldValuesQueryHandler(
        ICustomFieldValueRepository customFieldValues,
        IEntityFieldValueRepository entityFieldValues,
        IFieldOptionRepository fieldOptions,
        IFieldVersionRepository fieldVersions)
    {
        _customFieldValues = customFieldValues;
        _entityFieldValues = entityFieldValues;
        _fieldOptions = fieldOptions;
        _fieldVersions = fieldVersions;
    }

    public async Task<Result<ReconciliationReport>> Handle(
        ReconcileEntityFieldValuesQuery request, CancellationToken ct)
    {
        var sourceValues = await _customFieldValues.AsNoTrackingIgnoreFilters().ToListAsync(ct);
        var targetValues = await _entityFieldValues.AsNoTrackingIgnoreFilters().ToListAsync(ct);

        // Wave 1 Step 1.4 (D22): optional entity-type scope, so an operator can ask
        // "is entity type X safe to flip?" specifically rather than only ever seeing
        // the whole-table picture. Omitted/null preserves the exact pre-1.4 behavior.
        if (request.EntityTypeKey is { } entityTypeKey)
        {
            sourceValues = sourceValues.Where(v => v.EntityTypeKey == entityTypeKey).ToList();
            targetValues = targetValues.Where(v => v.EntityTypeKey == entityTypeKey).ToList();
        }

        var targetById = targetValues.ToDictionary(v => v.Id);

        // Bulk-load every FieldVersion for every FieldDefinitionId referenced
        // by either side -- covers the narrow edge case of a source row
        // soft-deleted after being migrated (its CustomFieldId would
        // otherwise be missing from a source-values-only definition set,
        // but its already-created target row's FieldVersionId still needs a
        // ValueType resolution below).
        var definitionIds = sourceValues.Select(v => v.CustomFieldId)
            .Concat(targetValues.Select(v => v.FieldDefinitionId))
            .Distinct()
            .ToList();
        var versions = await _fieldVersions.GetByDefinitionIdsAsync(definitionIds, ct);

        // D15's "resolves to an existing FieldDefinition" is interpreted here
        // as "has a Published FieldVersion twin" -- the same gate the
        // historical backfill (Task 6, BackfillEntityFieldValuesCommandHandler)
        // and the live dual-write (Task 5) both use to decide whether a
        // source value could produce a target row at all. A definition with
        // only a Draft/Deprecated/Archived version and no Published one is
        // the backfill's own ValuesSkippedNoDefinitionTwin population --
        // a real, separately-tracked gap, not drift. Counting such a value
        // in the filtered source set would produce a false RowCountParity
        // failure for a value the dual-write mechanism was never expected
        // to migrate in the first place.
        var definitionIdsWithPublishedVersion = versions
            .Where(v => v.Status == FieldVersionStatus.Published)
            .Select(v => v.FieldDefinitionId)
            .ToHashSet();

        var filteredSource = sourceValues
            .Where(v => definitionIdsWithPublishedVersion.Contains(v.CustomFieldId))
            .ToList();

        // ValueType keyed by the EXACT FieldVersionId stamped on the target
        // row, not the currently-Published version for that definition.
        var valueTypeByVersionId = versions.ToDictionary(v => v.Id, v => v.ValueType);

        var targetOptionLabels = (await _fieldOptions.AsNoTrackingIgnoreFilters().ToListAsync(ct))
            .ToDictionary(o => o.Id, o => o.LabelEn);

        var selectWithNonBlankSource = 0;
        var selectWithResolvedOptionId = 0;
        var labelMismatches = new List<Guid>();
        var scalarMismatches = new List<Guid>();

        foreach (var source in sourceValues.Where(v => targetById.ContainsKey(v.Id)))
        {
            var target = targetById[source.Id];

            // A target row with a non-null ValueOptionId is unambiguously a
            // resolved Select value regardless of ValueType lookup success;
            // otherwise fall back to the bulk-loaded FieldVersion.ValueType
            // so an UNRESOLVED Select value (label match failed, D14) is
            // still counted in the non-blank-source denominator.
            var isSelect = target.ValueOptionId is not null
                || (valueTypeByVersionId.TryGetValue(target.FieldVersionId, out var valueType)
                    && valueType == CustomFieldValueType.Select);

            // Wave 1 Step 1.4 (D23): full scalar-equality shadow-diff across all 4
            // non-Select columns -- the pre-existing Select-only label check below
            // stays exactly as it was; Select values are compared by label, not by
            // raw ValueText/ValueOptionId, so they're deliberately excluded here.
            if (!isSelect)
            {
                var scalarsMatch = source.ValueText == target.ValueText
                    && source.ValueNumber == target.ValueNumber
                    && source.ValueBoolean == target.ValueBoolean
                    && source.ValueDate == target.ValueDate;

                if (!scalarsMatch)
                {
                    scalarMismatches.Add(source.Id);
                }
            }

            if (!isSelect || string.IsNullOrWhiteSpace(source.ValueText))
            {
                continue;
            }

            selectWithNonBlankSource++;

            if (target.ValueOptionId is { } optionId)
            {
                selectWithResolvedOptionId++;

                // Ordinal, in C# -- never a SQL-level string comparison
                // (collation trap; no UseCollation exists anywhere in this
                // backend, per D15).
                if (targetOptionLabels.TryGetValue(optionId, out var label)
                    && !string.Equals(label, source.ValueText, StringComparison.Ordinal))
                {
                    labelMismatches.Add(source.Id);
                }
            }
        }

        var nonNullRate = selectWithNonBlankSource == 0
            ? 1.0
            : (double)selectWithResolvedOptionId / selectWithNonBlankSource;

        return new ReconciliationReport(
            FilteredSourceValueCount: filteredSource.Count,
            TargetValueCount: targetValues.Count,
            RowCountParity: filteredSource.Count == targetValues.Count,
            SelectValuesWithNonBlankSource: selectWithNonBlankSource,
            SelectValuesWithResolvedOptionId: selectWithResolvedOptionId,
            ValueOptionIdNonNullRate: nonNullRate,
            LabelRoundTripMismatches: labelMismatches.Count,
            LabelRoundTripMismatchSourceIds: labelMismatches,
            ScalarMismatches: scalarMismatches.Count,
            ScalarMismatchSourceIds: scalarMismatches);
    }
}
