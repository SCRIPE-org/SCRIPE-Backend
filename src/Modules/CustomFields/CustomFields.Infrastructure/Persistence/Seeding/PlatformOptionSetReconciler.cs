using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Infrastructure.Persistence.Seeding;

/// <summary>
/// What one seed run should do to a platform option-set version's items.
/// </summary>
/// <param name="ToInsert">Codes the standard has gained since the last run.</param>
/// <param name="ToUpdate">
/// Rows whose label, order or status has drifted from the vendored revision. Mutated in place, so
/// <c>Id</c> survives -- which is the whole reason this is a reconcile and not a rewrite.
/// </param>
/// <param name="ToDeactivate">
/// Rows whose code the standard has withdrawn. Deactivated, never deleted and never soft-deleted.
/// </param>
/// <param name="Untouched">Rows already identical to the vendored revision.</param>
/// <summary>
/// Represents the PlatformOptionSetItemPlan type.
/// </summary>
public sealed record PlatformOptionSetItemPlan(
    IReadOnlyList<OptionSetItem> ToInsert,
    IReadOnlyList<OptionSetItem> ToUpdate,
    IReadOnlyList<OptionSetItem> ToDeactivate,
    IReadOnlyList<OptionSetItem> Untouched
)
{
    /// <summary>
    /// True when the vendored revision already matches what is stored. The seeder skips its save
    /// entirely in that case, which is what makes a re-run genuinely free rather than merely
    /// harmless.
    /// </summary>
    public bool IsNoOp => ToInsert.Count == 0 && ToUpdate.Count == 0 && ToDeactivate.Count == 0;
}

/// <summary>
/// Reconciles one platform option-set version's <see cref="OptionSetItem"/> rows against a
/// vendored revision. Deliberately free of EF and of any handler, so every rule below can be tested
/// against plain objects -- the same separation <c>OptionSetMaterialiser</c> keeps, and for the same
/// reason.
///
/// <para>
/// <b>The rules are the materialiser's, one level up.</b> Match by identity rather than by
/// position, mutate in place so ids survive, deactivate rather than delete. Where the materialiser
/// matches a <c>FieldOption</c> to its <c>OptionSetItem</c> by <c>OptionSetItemId</c>, this matches
/// an <c>OptionSetItem</c> to its vendored row by <c>Key</c> -- and that is the right identity here
/// for a reason specific to reference data: the key is not ours. "EG" is Egypt because ISO says so,
/// permanently, in every revision. There is no rename to follow because there is nothing else the
/// code could come to mean.
/// </para>
///
/// <para>
/// <b>Why this reconciles a PUBLISHED version instead of publishing a new one.</b> The aggregate
/// treats a published version as immutable, and the admin API enforces that -- a Published version
/// refuses edits. That rule protects the meaning of stored values, and it has to, because a
/// tenant-authored list's keys are arbitrary and its labels carry the meaning. A vendored standard
/// inverts that: the key carries the meaning and the label is presentation. So "Turkey" becoming
/// "TÃ¼rkiye" is a correction to how a value renders, not a change to what it means, and it must
/// reach every field already bound -- which minting a new version would specifically prevent, since
/// publishing moves nothing that is already bound. A withdrawn code is the one case that does
/// change what is offered, and that is handled by deactivation, which is non-destructive by
/// construction.
/// </para>
///
/// <para>
/// The fence that makes this safe is <c>OptionSet.IsSystemManaged</c>: on a system-managed set the
/// admin API refuses every write path -- metadata, new version, draft edit, publish -- so this
/// seeder is the only writer that exists, and there is no second author whose edits an in-place
/// reconcile could silently overwrite.
/// </para>
/// </summary>
public static class PlatformOptionSetReconciler
{
    /// <summary>
    /// Builds the plan. A plan is inert until a caller applies it, except that rows in
    /// <paramref name="existing"/> destined for update or deactivation are mutated here -- exactly
    /// as <c>OptionSetMaterialiser.Plan</c> mutates the rows it returns, so a tracked entity is
    /// already carrying its new values by the time the caller saves.
    /// </summary>
    /// <param name="existing">
    /// Every item currently on the version, INCLUDING soft-deleted ones. The
    /// <c>(OptionSetVersionId, Key)</c> unique index has no soft-delete filter, so a soft-deleted
    /// row still occupies its key: inserting a fresh row for that key would fail at SaveChanges.
    /// A soft-deleted row whose code is still in the standard is resurrected instead.
    /// </param>
    /// <param name="desired">The vendored revision.</param>
    /// <param name="versionId">The version receiving any inserted rows.</param>
    public static PlatformOptionSetItemPlan Plan(
        IReadOnlyList<OptionSetItem> existing,
        IReadOnlyList<PlatformOptionSetItemSpec> desired,
        Guid versionId
    )
    {
        // Case-insensitive, matching OptionSetItemValidation and the materialiser's collision check.
        // No standard vendored here has two codes differing only in case, but a comparison that
        // disagreed with the write paths would be a latent duplicate-key failure rather than a
        // stylistic difference.
        var byKey = existing
            .GroupBy(i => i.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var toInsert = new List<OptionSetItem>();
        var toUpdate = new List<OptionSetItem>();
        var untouched = new List<OptionSetItem>();

        foreach (var spec in desired)
        {
            if (!byKey.TryGetValue(spec.Key, out var row))
            {
                toInsert.Add(
                    new OptionSetItem
                    {
                        Id = Guid.NewGuid(),
                        // Null: this is a platform set, inherited by every tenant. A binding tenant's
                        // field materialises these into ITS OWN FieldOption rows stamped with its
                        // tenant -- see OptionSetMaterialiser -- which is the mechanism that keeps
                        // copying tenant-safe.
                        TenantId = null,
                        OptionSetVersionId = versionId,
                        Key = spec.Key,
                        LabelEn = spec.LabelEn,
                        LabelAr = spec.LabelAr,
                        SortOrder = spec.SortOrder,
                        Status = FieldOptionStatus.Active,
                        ConcurrencyStamp = Guid.NewGuid(),
                    }
                );
                continue;
            }

            if (!NeedsUpdate(row, spec))
            {
                untouched.Add(row);
                continue;
            }

            // Resurrect before applying. A soft-deleted row can only exist here if something outside
            // this seeder deleted it; leaving it deleted while its code is still in the standard
            // would drop the option and leave its key occupied, so nothing could replace it either.
            row.IsDeleted = false;
            row.DeletedAt = null;
            row.DeletedBy = null;

            row.LabelEn = spec.LabelEn;
            row.LabelAr = spec.LabelAr;
            row.SortOrder = spec.SortOrder;
            // Back to Active on purpose: a code that was withdrawn and later reinstated -- which ISO
            // 3166-1 has done -- comes back as the same row, so every value stored against it keeps
            // resolving. Inserting a second row for the same code is not available anyway: the
            // unique index would refuse it.
            row.Status = FieldOptionStatus.Active;
            row.ConcurrencyStamp = Guid.NewGuid();

            toUpdate.Add(row);
        }

        var desiredKeys = desired.Select(d => d.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var toDeactivate = existing
            .Where(i => !desiredKeys.Contains(i.Key))
            // Already-deactivated rows are not re-deactivated, so a second run over the same
            // revision is a no-op rather than a stream of no-change updates.
            .Where(i => i.Status != FieldOptionStatus.Deactivated)
            .ToList();

        foreach (var row in toDeactivate)
        {
            // THE WITHDRAWAL RULE. Deactivated, not Deleted and not soft-deleted:
            //   * the row survives, so every FieldOption.OptionSetItemId pointing at it still
            //     resolves, and so does every EntityFieldValue.ValueOptionId behind those;
            //   * because the row survives, the materialiser still SEES it on the next bind and
            //     copies the Deactivated status onto the bound field's own option -- so the option
            //     stops being offered to new records while continuing to render on existing ones,
            //     which is precisely what FieldOptionStatus.Deactivated means;
            //   * FieldOptionStatus.Deleted is not available to a seeder at all: its own doc comment
            //     requires an explicit remap-or-blank decision on every referencing value, and that
            //     is not a decision a background seed run may take on an administrator's behalf.
            row.Status = FieldOptionStatus.Deactivated;
            row.ConcurrencyStamp = Guid.NewGuid();
        }

        return new PlatformOptionSetItemPlan(toInsert, toUpdate, toDeactivate, untouched);
    }

    /// <summary>
    /// Whether the stored row already says what the vendored revision says. Key is not compared:
    /// the row was found BY key, so it matches by construction.
    /// </summary>
    private static bool NeedsUpdate(OptionSetItem row, PlatformOptionSetItemSpec spec) =>
        row.IsDeleted
        || !string.Equals(row.LabelEn, spec.LabelEn, StringComparison.Ordinal)
        || !string.Equals(row.LabelAr, spec.LabelAr, StringComparison.Ordinal)
        || row.SortOrder != spec.SortOrder
        || row.Status != FieldOptionStatus.Active;
}
