using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Helpers;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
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
///
/// <para>
/// Wave 3.1 Task 9 (ruling R4). Two gaps closed, both flagged by Tasks 6/7/8's
/// own reports as things this handler could not yet see:
/// <list type="bullet">
/// <item>Gap A -- <c>scalarsMatch</c> only ever compared the original four
/// columns. Task 3 added three more (<c>ValueDateOnly</c>,
/// <c>ValueTimeZoneId</c>, <c>ValueLongText</c>) to both tables; drift in any
/// of them was invisible.</item>
/// <item>Gap B -- MultiSelect (Task 8) is this module's first one-to-many
/// value type. Every check above compares PARENT rows only and knows nothing
/// about <see cref="EntityFieldValueOption"/> child rows, so a MultiSelect
/// value that lost, gained, or reordered a selection in the dual-write would
/// report a perfectly Clean verdict.</item>
/// </list>
/// <see cref="IEntityFieldValueOptionRepository"/> is added purely to close
/// Gap B; it is read the same way every other repository in this handler is
/// (<c>AsNoTrackingIgnoreFilters</c>, bulk, no scoping filter applied at the
/// query level) -- this is a cross-tenant diagnostic report, not a
/// tenant-scoped read, so the repository's own
/// <c>GetByEntityFieldValueIdsAsync</c> (built for the tenant-scoped, tracked
/// save path) is deliberately NOT used here.
/// </para>
///
/// <para>
/// Wave 3.4 blocker phase (finding P3): Gap A above was closed for the 7
/// columns that existed at the time, then went stale twice more without this
/// file being touched -- Wave 3.3 Task A's <c>ValueCurrencyCode</c> and Wave
/// 4's <c>ValueTargetEntityTypeKey</c>/<c>ValueTargetEntityId</c> pair (the
/// entire stored value for File, Image, EntityReference and UserReference)
/// were never added to the hand-enumerated list, so drift in any of them
/// reported a false Clean. <c>scalarsMatch</c> now compares
/// <c>source.ToReader() == target.ToReader()</c> instead of naming columns:
/// <see cref="ValueColumnReader"/> is a record, so <c>==</c> is structural
/// equality over every property it declares, and <see cref="ValueColumnMapping"/>
/// is the one place both entities are mapped onto it. A future column still
/// needs a <see cref="ValueColumnWriter"/>/<see cref="ValueColumnReader"/>
/// accessor to be readable/writable at all (ruling R9's own compile-time
/// guard already forces that); once it has one, this comparison covers it
/// automatically, with no fifth edit to this file.
/// </para>
/// </summary>
public sealed class ReconcileEntityFieldValuesQueryHandler
    : IRequestHandler<ReconcileEntityFieldValuesQuery, Result<ReconciliationReport>>
{
    private readonly ICustomFieldValueRepository _customFieldValues;
    private readonly IEntityFieldValueRepository _entityFieldValues;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IEntityFieldValueOptionRepository _entityFieldValueOptions;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public ReconcileEntityFieldValuesQueryHandler(
        ICustomFieldValueRepository customFieldValues,
        IEntityFieldValueRepository entityFieldValues,
        IFieldOptionRepository fieldOptions,
        IFieldVersionRepository fieldVersions,
        IEntityFieldValueOptionRepository entityFieldValueOptions,
        IValueTypeHandlerRegistry registry,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _customFieldValues = customFieldValues;
        _entityFieldValues = entityFieldValues;
        _fieldOptions = fieldOptions;
        _fieldVersions = fieldVersions;
        _entityFieldValueOptions = entityFieldValueOptions;
        _registry = registry;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _l = localizer;
    }

    public async Task<Result<ReconciliationReport>> Handle(
        ReconcileEntityFieldValuesQuery request, CancellationToken ct)
    {
        // Defense in depth, same idiom as every other handler on this ops
        // controller (e.g. BackfillEntityFieldValuesCommandHandler): the
        // endpoint is [PermissionRequired] + [AdminOnly], and the permission
        // itself is PlatformOnly (PermissionAuthorizationHandler re-checks
        // that server-side too) -- but PlatformOnly only proves "caller has
        // no tenantId claim", not "caller is the platform Super Admin". A
        // TenantId=null platform admin who is not IsProtected/IsSuperAdmin's
        // true holder could otherwise be handed this permission on a lesser
        // platform role and read this cross-tenant report, contradicting
        // this endpoint's own permission description ("SuperAdmin-only").
        if (!_currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.backfill.forbiddenNotSuperAdmin"]);
        }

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

        // Wave 3.1 Task 9 (ruling R4, Gap B): every EntityFieldValueOption child
        // row, bulk-loaded and grouped by its parent EntityFieldValue.Id -- same
        // "load everything, join in memory" shape this handler already uses for
        // FieldOption above (this is a cross-tenant diagnostic, not a
        // tenant-scoped read, so there is no cheaper pre-filter available: the
        // child rows carry no EntityTypeKey of their own to filter by before the
        // per-pair loop resolves their parent). Ordered by SortOrder ascending
        // within each group -- EntityFieldValueOption.SortOrder is the order the
        // user SELECTED in (see that entity's own doc comment), which is the
        // same order MultiSelectValueTypeHandler.Write serialises into ValueText
        // (R5) -- NOT FieldOption's own admin-authored SortOrder, a different
        // column on a different entity.
        var childOptionsByParentId = (await _entityFieldValueOptions.AsNoTrackingIgnoreFilters().ToListAsync(ct))
            .GroupBy(o => o.EntityFieldValueId)
            .ToDictionary(g => g.Key, g => g.OrderBy(o => o.SortOrder).ToList());

        var selectWithNonBlankSource = 0;
        var selectWithResolvedOptionId = 0;
        var labelMismatches = new List<Guid>();
        var scalarMismatches = new List<Guid>();
        var joinKeyMismatches = new List<Guid>();
        var multiSelectChildLabelMismatches = new List<Guid>();
        var multiSelectChildTenantMismatches = new List<Guid>();

        foreach (var source in sourceValues.Where(v => targetById.ContainsKey(v.Id)))
        {
            var target = targetById[source.Id];

            // Resolved once per row and shared by every classification below --
            // the version-STAMPED type off FieldVersion, never CustomField's own
            // current ValueType (this handler's deliberate, already-reviewed
            // convention from Step 1.4, see this class's own doc comment).
            var hasValueType = valueTypeByVersionId.TryGetValue(target.FieldVersionId, out var valueType);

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
            // above.
            //
            // NOTE (Wave 3.1 Task 9): MultiSelect also has HasOptions: true (Task 8), so
            // isSelect is ALSO true for MultiSelect rows -- unchanged, deliberate D34
            // behaviour, not a Task 9 regression. target.ValueOptionId is never set for
            // MultiSelect (child rows carry the multiplicity instead), so a MultiSelect
            // row always falls through the `target.ValueOptionId is { } optionId` branch
            // below without ever being counted as "resolved" -- a real, pre-existing
            // dilution of SelectValuesWithNonBlankSource/ValueOptionIdNonNullRate for
            // MultiSelect volume. Left as-is: that figure is a measured baseline (D15),
            // never gated, and fixing its semantics for a second options-owning type is
            // a separate, non-blocking finding -- not touched here to keep this task's
            // diff to what R4 actually asks for (see this task's own report).
            var isSelect = target.ValueOptionId is not null || (hasValueType && _registry.OwnsOptions(valueType));

            var isMultiSelect = hasValueType && valueType == CustomFieldValueType.MultiSelect;

            // Wave 1 Step 1.4 (D23): full scalar-equality shadow-diff. Widened in Wave
            // 3.1 Task 9 (Gap A) from the original 4 columns to 7 by hand (Task 3 added
            // ValueDateOnly/ValueTimeZoneId/ValueLongText to both tables, R6/R7/R8), and
            // that hand-enumerated list then went stale twice more without this handler
            // being touched: Wave 3.3 Task A added ValueCurrencyCode (R2) and Wave 4
            // added the ValueTargetEntityTypeKey/ValueTargetEntityId target pair -- the
            // ENTIRE stored value for File, Image, EntityReference and UserReference --
            // and this comparison kept silently reporting Clean for drift in any of the
            // three, because nothing here referenced them. That is the fourth time this
            // exact list has gone stale (see this class's own Gap A note above for the
            // first).
            //
            // Wave 3.4 blocker-phase fix (P3): stop hand-enumerating columns here at
            // all. <see cref="ValueColumnReader"/> is the one place in the module that
            // already enumerates the full column set for read purposes -- Wave/Task 2's
            // own ruling R9 made every one of its properties a required positional
            // constructor parameter specifically so a column added there without a
            // corresponding accessor fails to COMPILE, and <see cref="ValueColumnMapping"/>
            // is the only place that builds one from either entity. ValueColumnReader is
            // a `record`, so `==` is the compiler-synthesized structural equality over
            // EVERY property it declares -- comparing `source.ToReader() == target.ToReader()`
            // therefore compares whatever the FULL column set is at any given time, not a
            // list this handler must remember to keep in sync. The next value column any
            // wave adds must still be wired into ValueColumnMapping's four methods to be
            // readable/writable at all (R9); once it is, this comparison picks it up for
            // free, with no edit to this file. This is the structural fix the brief asked
            // for, not a fifth manual patch to the same recurring defect.
            //
            // Step 1.4 final-review Fix 3 still holds under the new shape: this runs for
            // EVERY row, including Select -- the live cutover read (ExtractScalar) reads
            // Select's scalar straight from ValueText, so a drift in target.ValueText
            // while target.ValueOptionId still happens to resolve to a matching label
            // would otherwise be invisible to this report. For any row whose type doesn't
            // own a given column, that column trivially matches null == null on both
            // sides -- harmless, same reasoning the original 4 columns already relied on.
            // The pre-existing Select-only label round-trip check below, and the
            // MultiSelect child-row checks further down, remain ADDITIONAL, separate
            // signals -- ValueColumnReader does not include ValueOptionId or the
            // MultiSelect child rows, so neither of those checks becomes redundant here.
            //
            // Date transition-window decision (Task 6, ruling R6): an existing Date row
            // legitimately has ValueDate populated and ValueDateOnly null until the
            // separate, re-runnable data-move command runs. That is NOT drift: dual-write
            // always writes both tables identically (Write() is called once per table
            // with the same validatedScalar), so an un-migrated row has ValueDateOnly ==
            // null on BOTH sides and ValueDate == <the same residue> on BOTH sides -- the
            // record's own per-property equality already reports "match" for that case,
            // with no special-casing needed. A comparison that instead flagged
            // "ValueDateOnly is null while the row's definition is Date-typed" as its OWN
            // failure -- treating not-yet-migrated as drift, per-side, regardless of
            // source/target agreement -- would Block the verdict on virtually every Date
            // row in every environment (the move command has not run anywhere yet, per
            // Task 6's own report), which is exactly the "worse than no check" failure
            // this task was warned against. The one real risk window is narrower and
            // self-healing: the move command runs its two tables as independent passes
            // within one run (Task 6), so a report pulled mid-run could observe one table
            // converted and the other not yet -- a genuine cross-table difference,
            // correctly flagged as a (transient) scalar mismatch by the record's own `==`,
            // and it clears itself once that run completes or is re-run. This fails in
            // the conservative direction (a temporary false Blocked during an active,
            // monitored migration run, never a false Clean), matching this handler's own
            // established risk posture elsewhere (see the isEmpty/C2 comment above on
            // "false negative, never a false positive").
            var scalarsMatch = source.ToReader() == target.ToReader();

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

            // Wave 3.1 Task 9 (ruling R4, Gap B): for a MultiSelect target row, the
            // child rows (EntityFieldValueOption) are the truth (R5) -- ValueText is
            // only the parity carrier. RowSetParity/scalarsMatch above can both be
            // perfectly green while the child table itself lost, gained, or reordered
            // a selection (e.g. a bug in the option-write seam that writes ValueText
            // correctly but mis-diffs the child rows), so this is checked
            // independently and unconditionally for every MultiSelect pair, never
            // short-circuited by the isSelect/blank-source continue below.
            if (isMultiSelect)
            {
                var children = childOptionsByParentId.TryGetValue(target.Id, out var childList)
                    ? childList
                    : new List<EntityFieldValueOption>();

                // R1's TenantId-mirrors-parent assertion: a child row's TenantId must
                // equal its parent's exactly, never independently -- BaseDbContext.
                // ApplyTenantFilters finds its filter target by reflection on a
                // property literally named "TenantId", so a drifted child TenantId
                // silently makes that option invisible under the wrong tenant scope
                // (or visible under the wrong one) rather than merely stale.
                if (children.Any(c => c.TenantId != target.TenantId))
                {
                    multiSelectChildTenantMismatches.Add(source.Id);
                }

                // Child rows resolved to labels via the SAME bulk FieldOption lookup
                // the pre-existing Select label check already uses (targetOptionLabels),
                // ordered by SortOrder (user-selection order, matches Write's own
                // serialisation order) -- compared as an ORDERED sequence against the
                // source ValueText split on R5's delimiter (CustomFieldOptionsParser,
                // the same parser MultiSelectValueTypeHandler.Project reuses). Sequence,
                // not set: R5 requires byte-identical serialisation order, so a genuine
                // reorder between the child rows and ValueText is real drift, not noise.
                // An unresolvable FieldOptionId (missing from targetOptionLabels) maps to
                // an empty string rather than being silently skipped -- unlike the
                // pre-existing Select label check's own TryGetValue-and-skip shape, this
                // is a deliberately stricter default for a brand-new check: it can never
                // match a real (non-empty) source label, so it always surfaces as a
                // mismatch rather than silently passing.
                var sourceLabels = CustomFieldOptionsParser.ParseOptions(source.ValueText);
                var childLabels = children
                    .Select(c => targetOptionLabels.TryGetValue(c.FieldOptionId, out var label) ? label : string.Empty)
                    .ToArray();

                if (!childLabels.SequenceEqual(sourceLabels, StringComparer.Ordinal))
                {
                    multiSelectChildLabelMismatches.Add(source.Id);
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
        // Wave 3.1 Task 9 (ruling R4, Gap B): both new MultiSelect child-row checks
        // gate, following the exact same fix-round-2/R3 precedent that promoted
        // LabelRoundTripMismatches above from a measured figure to a blocking
        // condition. Neither is a "measured baseline" the way ValueOptionIdNonNullRate
        // is (D15) -- both are genuine drift counts with no architecturally-expected
        // non-zero floor, so leaving either ungated at the last gate before an
        // irreversible drop would recreate the exact false-green shape this report has
        // already been fixed for twice.
        if (multiSelectChildLabelMismatches.Count > 0)
            blockingReasons.Add($"{multiSelectChildLabelMismatches.Count} MultiSelect child-row label mismatch(es).");
        if (multiSelectChildTenantMismatches.Count > 0)
            blockingReasons.Add($"{multiSelectChildTenantMismatches.Count} MultiSelect child-row tenant mismatch(es).");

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
            MultiSelectChildLabelMismatches: multiSelectChildLabelMismatches.Count,
            MultiSelectChildLabelMismatchSourceIds: multiSelectChildLabelMismatches,
            MultiSelectChildTenantMismatches: multiSelectChildTenantMismatches.Count,
            MultiSelectChildTenantMismatchSourceIds: multiSelectChildTenantMismatches,
            Verdict: verdict,
            BlockingReasons: blockingReasons);
    }
}
