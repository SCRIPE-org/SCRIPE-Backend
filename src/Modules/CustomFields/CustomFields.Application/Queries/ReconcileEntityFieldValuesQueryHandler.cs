using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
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
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ILocalizer _l;

    public ReconcileEntityFieldValuesQueryHandler(
        ICustomFieldValueRepository customFieldValues,
        IEntityFieldValueRepository entityFieldValues,
        IFieldOptionRepository fieldOptions,
        IFieldVersionRepository fieldVersions,
        IValueTypeHandlerRegistry registry,
        IEntityTypeRegistry entityTypes,
        ILocalizer localizer)
    {
        _customFieldValues = customFieldValues;
        _entityFieldValues = entityFieldValues;
        _fieldOptions = fieldOptions;
        _fieldVersions = fieldVersions;
        _registry = registry;
        _entityTypes = entityTypes;
        _l = localizer;
    }

    public async Task<Result<ReconciliationReport>> Handle(
        ReconcileEntityFieldValuesQuery request, CancellationToken ct)
    {
        // Step 1.4 final-review Fix 1 (Problem B): a typo'd/unregistered
        // entityTypeKey previously fell straight through to an empty
        // 0/0/RowSetParity:true report -- a perfect green for an entity type
        // that doesn't exist. Validate against the same IEntityTypeRegistry every
        // other CustomFields handler uses, reusing the exact same error key/shape
        // (customFields.unknownEntityType) rather than inventing new error text.
        if (request.EntityTypeKey is { } requestedEntityTypeKey && _entityTypes.Get(requestedEntityTypeKey) is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = requestedEntityTypeKey }]);
        }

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

        // Step 1.4 final-review Fix 4: optional per-tenant scope. The thing actually
        // being gated by the cutover flag is per-tenant, so a green global report
        // doesn't prove any specific tenant is clean (and a red one might be caused
        // entirely by an unrelated tenant). "TenantId == null OR TenantId == this
        // tenant" matches the tenant-scoped-OR-global convention already established
        // for this same data (see the global (TenantId == null) row handling above
        // and SaveEntityCustomFieldValuesCommandHandler's tie-break logic) -- a
        // strict equality would incorrectly exclude legitimate global rows.
        if (request.TenantId is { } tenantId)
        {
            sourceValues = sourceValues.Where(v => v.TenantId == tenantId || v.TenantId == null).ToList();
            targetValues = targetValues.Where(v => v.TenantId == tenantId || v.TenantId == null).ToList();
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
        // in the filtered source set would produce a false RowSetParity
        // failure for a value the dual-write mechanism was never expected
        // to migrate in the first place.
        var definitionIdsWithPublishedVersion = versions
            .Where(v => v.Status == FieldVersionStatus.Published)
            .Select(v => v.FieldDefinitionId)
            .ToHashSet();

        // Step 1.4 final-review Fix 1 (Problem A): capture the count BEFORE the
        // Published-twin filter below, scoped only by entity-type/tenant (if
        // requested) -- this is what makes the degenerate "0 filtered / 0 target /
        // RowSetParity: true" case distinguishable from "nothing to migrate".
        var unfilteredSourceValueCount = sourceValues.Count;

        var filteredSource = sourceValues
            .Where(v => definitionIdsWithPublishedVersion.Contains(v.CustomFieldId))
            .ToList();

        // How many source rows were excluded from the parity denominator specifically
        // because their definition has no Published FieldVersion twin -- these are
        // exactly the rows GetEntityCustomFieldValuesQueryHandler would still return
        // (from CustomField, unconditionally) but read back as null under cutover,
        // while the old shape returns the real value. RowSetParity alone can't
        // surface this; an operator needs this figure to know it's non-zero.
        var sourceValuesExcludedNoDefinitionTwin = unfilteredSourceValueCount - filteredSource.Count;

        // ValueType keyed by the EXACT FieldVersionId stamped on the target
        // row, not the currently-Published version for that definition.
        var valueTypeByVersionId = versions.ToDictionary(v => v.Id, v => v.ValueType);

        var targetOptionLabels = (await _fieldOptions.AsNoTrackingIgnoreFilters().ToListAsync(ct))
            .ToDictionary(o => o.Id, o => o.LabelEn);

        var selectWithNonBlankSource = 0;
        var selectWithResolvedOptionId = 0;
        var labelMismatches = new List<Guid>();
        var scalarMismatches = new List<Guid>();
        var joinKeyMismatches = new List<Guid>();

        foreach (var source in sourceValues.Where(v => targetById.ContainsKey(v.Id)))
        {
            var target = targetById[source.Id];

            // A target row with a non-null ValueOptionId is unambiguously a
            // resolved Select value regardless of ValueType lookup success;
            // otherwise fall back to the bulk-loaded FieldVersion.ValueType
            // so an UNRESOLVED Select value (label match failed, D14) is
            // still counted in the non-blank-source denominator.
            //
            // Wave 2 Step 2.1 Task 10 (D34): registry-driven Options-ownership check
            // (SelectOptionsOwnership.OwnsOptions) replaces this handler's own hardcoded
            // `valueType == CustomFieldValueType.Select` comparison. D31 preserved: the
            // registry lookup is keyed by `valueType`, resolved from valueTypeByVersionId
            // above -- the version-STAMPED type off FieldVersion, never CustomField's own
            // current ValueType (this handler's deliberate, already-reviewed convention
            // from Step 1.4, see this class's own doc comment).
            var isSelect = target.ValueOptionId is not null
                || (valueTypeByVersionId.TryGetValue(target.FieldVersionId, out var valueType)
                    && _registry.OwnsOptions(valueType));

            // Wave 1 Step 1.4 (D23): full scalar-equality shadow-diff across all 4
            // scalar columns. Step 1.4 final-review Fix 3: this now runs for EVERY
            // row, including Select -- the live cutover read (ExtractScalar) reads
            // Select's scalar straight from ValueText, so a drift in target.ValueText
            // while target.ValueOptionId still happens to resolve to a matching label
            // would otherwise be invisible to this report. For a Select row only
            // ValueText is ever populated on either side, so ValueNumber/
            // ValueBoolean/ValueDate trivially match null == null -- harmless. The
            // pre-existing Select-only label round-trip check below is an ADDITIONAL,
            // separate signal and is unchanged.
            var scalarsMatch = source.ValueText == target.ValueText
                && source.ValueNumber == target.ValueNumber
                && source.ValueBoolean == target.ValueBoolean
                && source.ValueDate == target.ValueDate;

            if (!scalarsMatch)
            {
                scalarMismatches.Add(source.Id);
            }

            // Step 1.4 final-review Fix 1 (Problem C): the pairing above is by Id
            // alone -- it never asserts the target row actually agrees with the
            // source row on the keys the live cutover read actually joins/filters
            // on (FieldDefinitionId/CustomFieldId, OwnerEntityId, EntityTypeKey,
            // TenantId). A twin row with a correct scalar payload but a drifted
            // TenantId, for example, would be invisible to a real cutover read
            // (filtered out by the tenant scope) while row-count/scalar parity above
            // still shows green. Tracked independently of the scalar/label checks.
            var joinKeysMatch = target.FieldDefinitionId == source.CustomFieldId
                && target.OwnerEntityId == source.OwnerEntityId
                && target.EntityTypeKey == source.EntityTypeKey
                && target.TenantId == source.TenantId;

            if (!joinKeysMatch)
            {
                joinKeyMismatches.Add(source.Id);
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

        // ValueOptionIdNonNullRate is deliberately NEVER added to blockingReasons
        // (fix round 3, R3 -- a split decision, not an oversight paired with the
        // LabelRoundTripMismatches gate below). Ruling D15 in
        // reports/SCRIPE_CustomFields_Wave1_Step1.3_DualWrite_Pre_Plan_Analysis.md
        // made this figure "a measured baseline, not gated": a non-zero, GROWING
        // null rate is architecturally expected under D14 (Options edits are not
        // tracked into FieldOption in this step), so gating it would eventually
        // make every scope permanently Blocked regardless of real data health. Do
        // not "fix" this into a gate -- see D15 before changing this.
        var nonNullRate = selectWithNonBlankSource == 0
            ? 1.0
            : (double)selectWithResolvedOptionId / selectWithNonBlankSource;

        // C1 fix (adversarial review, fix round 1): comparing CARDINALITIES
        // (filteredSource.Count == targetValues.Count) is NOT the same claim as
        // "every row round-tripped" -- the comparison loop above only walks the Id
        // INTERSECTION (`sourceValues.Where(v => targetById.ContainsKey(v.Id))`), so
        // a SYMMETRIC miss (N source rows never dual-written, plus an equal number
        // of unrelated orphan target rows) cancels out: equal counts, empty
        // intersection, every one of the four conditions reports green. Compare the
        // id SETS instead. Decision: this comparison (RowSetParity, renamed in fix
        // round 2 from RowCountParity so the field name matches what it actually
        // checks) now reports true SET equality (every id present on both sides),
        // not just equal counts -- this is a strictly stronger, more correct claim
        // for the same field, and every pre-existing test that asserted this field
        // already had matching or strictly-subset id sets, so this did not change
        // any prior result. Each direction gets its own named, counted blocking
        // reason instead of one ambiguous count-mismatch message.
        var filteredSourceIds = filteredSource.Select(v => v.Id).ToHashSet();
        var targetIds = targetById.Keys.ToHashSet();
        var sourceIdsMissingFromTarget = filteredSourceIds.Except(targetIds).ToList();
        var targetIdsMissingFromSource = targetIds.Except(filteredSourceIds).ToList();
        var rowSetParity = sourceIdsMissingFromTarget.Count == 0 && targetIdsMissingFromSource.Count == 0;

        // R3: a green verdict is read as permission to run an irreversible
        // migration, so it must be impossible to obtain one by accident. Two
        // ways a naive all-four-pass check reports a false green, both closed
        // here:
        //   - an unscoped report aggregates every entity type and every
        //     tenant, and proves nothing about the per-tenant-per-entity-type
        //     unit the cutover flag actually gates;
        //   - an empty scope satisfies all four conditions vacuously.
        var isScoped = request.EntityTypeKey is not null && request.TenantId is not null;

        // C2 fix (adversarial review, fix round 1): the tenant filter above
        // ("TenantId == tenantId || TenantId == null") deliberately admits
        // global/inherited rows into the real comparison -- correct for that
        // purpose, see the filter's own comment -- but that same OR means a
        // mistyped/nonexistent tenant id whose only "hits" are consistent global
        // rows leaves unfilteredSourceValueCount non-zero purely from rows that say
        // nothing about THIS tenant, so the plain zero-rows check alone never
        // fires. "Empty" (for verdict purposes) now also covers "a TenantId was
        // requested and not one single row -- source or target -- carries that
        // exact TenantId".
        //
        // Deliberately a data-only check, not a call to ITenantInfoResolver (fix
        // round 2 correction of a wrong claim that used to sit here: this project
        // already references Core.Application, where ITenantInfoResolver lives,
        // and Compliance/Entitlements already consume it directly for exactly this
        // kind of tenant-existence check -- wiring it in here would have been
        // architecturally legal, not a module-boundary violation). The real reason
        // this stayed data-only is narrower: this fix round's own scope limit to
        // four owned files, which would otherwise also have required fixing two
        // tests/API.IntegrationTests construction sites (adding a fake dependency
        // there just to keep them compiling with Docker unavailable to run them).
        // The data-only version also fails in the conservative direction either
        // way -- a genuinely-registered-but-not-yet-used tenant and a typo'd
        // tenant id both correctly report NotAssessable rather than a false Clean
        // (a false negative, never a false positive), which is the property that
        // actually matters here.
        var isEmpty = unfilteredSourceValueCount == 0
            || (request.TenantId is { } requestedTenantId
                && !sourceValues.Any(v => v.TenantId == requestedTenantId)
                && !targetValues.Any(v => v.TenantId == requestedTenantId));

        var blockingReasons = new List<string>();
        if (sourceIdsMissingFromTarget.Count > 0)
            blockingReasons.Add($"{sourceIdsMissingFromTarget.Count} source value(s) have no matching target row.");
        if (targetIdsMissingFromSource.Count > 0)
            blockingReasons.Add($"{targetIdsMissingFromSource.Count} target row(s) have no matching source value.");
        if (scalarMismatches.Count > 0)
            blockingReasons.Add($"{scalarMismatches.Count} scalar value mismatch(es).");
        if (sourceValuesExcludedNoDefinitionTwin > 0)
            blockingReasons.Add($"{sourceValuesExcludedNoDefinitionTwin} source value(s) have no definition twin.");
        if (joinKeyMismatches.Count > 0)
            blockingReasons.Add($"{joinKeyMismatches.Count} join-key mismatch(es).");
        // R3 (fix round 3): LabelRoundTripMismatches now gates, unlike
        // ValueOptionIdNonNullRate above. It is a genuine mismatch count (not a
        // measured baseline like the non-null rate), and Step 1.5 Part B's whole
        // purpose is dropping CustomField.Options -- label round-trip is the
        // evidence those options' text actually survived the move. Leaving this
        // ungated at the last gate before an irreversible drop was wrong. (Known
        // benign false-positive source: reordering a Select field's option list
        // can relabel a FieldOption row in place and register here with nothing
        // actually broken -- see the runbook's own write-up before assuming real
        // drift from this count alone.)
        if (labelMismatches.Count > 0)
            blockingReasons.Add($"{labelMismatches.Count} label round-trip mismatch(es).");

        var verdict =
            !isScoped ? DropReadinessVerdict.NotAssessable
            : isEmpty ? DropReadinessVerdict.NotAssessable
            : blockingReasons.Count > 0 ? DropReadinessVerdict.Blocked
            : DropReadinessVerdict.Clean;

        if (!isScoped)
            blockingReasons.Add("Report is not scoped to a single entity type and tenant; verdict is not assessable.");
        if (isEmpty)
            blockingReasons.Add("Scope contains no source values, or none scoped to the requested tenant specifically; verdict is not assessable.");

        // These are operator-facing diagnostics on an already-SuperAdmin-only
        // ops endpoint (CustomFieldsOpsController), not end-user copy -- not
        // routed through ILocalizer. Confirmed against the neighbouring ops
        // handlers' own diagnostic-string fields (BackfillValueFailureDetail.
        // ErrorMessage, RepairFailureDetail.ErrorMessage): both are populated
        // from raw ex.GetBaseException().Message, never through ILocalizer,
        // so this follows the same convention.
        return new ReconciliationReport(
            UnfilteredSourceValueCount: unfilteredSourceValueCount,
            SourceValuesExcludedNoDefinitionTwin: sourceValuesExcludedNoDefinitionTwin,
            FilteredSourceValueCount: filteredSource.Count,
            TargetValueCount: targetValues.Count,
            RowSetParity: rowSetParity,
            SelectValuesWithNonBlankSource: selectWithNonBlankSource,
            SelectValuesWithResolvedOptionId: selectWithResolvedOptionId,
            ValueOptionIdNonNullRate: nonNullRate,
            LabelRoundTripMismatches: labelMismatches.Count,
            LabelRoundTripMismatchSourceIds: labelMismatches,
            ScalarMismatches: scalarMismatches.Count,
            ScalarMismatchSourceIds: scalarMismatches,
            JoinKeyMismatches: joinKeyMismatches.Count,
            JoinKeyMismatchSourceIds: joinKeyMismatches,
            Verdict: verdict,
            BlockingReasons: blockingReasons);
    }
}
