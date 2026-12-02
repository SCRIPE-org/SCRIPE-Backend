using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// What binding or rebinding a <see cref="FieldVersion"/> to an <see cref="OptionSetVersion"/> should
/// do to that version's <see cref="FieldOption"/> rows.
///
/// <para>
/// Separated from any handler and from EF entirely, so the reconcile rules can be tested exhaustively
/// against plain objects. Every decision the P-4 design took lives in
/// <see cref="OptionSetMaterialiser.Plan"/>, and a plan is inert until a caller applies it.
/// </para>
/// </summary>
/// <param name="ToInsert">
/// New <see cref="FieldOption"/> rows to add, already stamped with tenant, provenance and sort order.
/// </param>
/// <param name="ToUpdate">
/// Existing set-owned rows whose label, colour, icon, order or status has drifted from the item they
/// came from. Mutated in place, so <c>Id</c> is preserved and every <c>ValueOptionId</c> pointing at
/// them keeps resolving.
/// </param>
/// <param name="ToDeactivate">
/// Set-owned rows whose source item is no longer in the target version. Deactivated, never deleted:
/// stored values still reference them and must stay readable, which is exactly what
/// <see cref="FieldOptionStatus.Deactivated"/> is for.
/// </param>
/// <param name="Untouched">Set-owned rows already identical to their source item.</param>
/// <param name="PreservedLocalCount">
/// Hand-authored rows (null provenance) left completely alone. Reported so a caller can tell an
/// admin what survived a rebind.
/// </param>
/// <summary>
/// Represents the MaterialisationPlan type.
/// </summary>
public sealed record MaterialisationPlan(
    IReadOnlyList<FieldOption> ToInsert,
    IReadOnlyList<FieldOption> ToUpdate,
    IReadOnlyList<FieldOption> ToDeactivate,
    IReadOnlyList<FieldOption> Untouched,
    int PreservedLocalCount
)
{
    public bool IsNoOp => ToInsert.Count == 0 && ToUpdate.Count == 0 && ToDeactivate.Count == 0;
}

/// <summary>
/// Copies an <see cref="OptionSetVersion"/>'s items into a bound <see cref="FieldVersion"/>'s own
/// <see cref="FieldOption"/> rows.
///
/// <para>
/// <b>Copied per bound version, never shared.</b> Each binding field gets its own rows, stamped with
/// that field's tenant. Sharing one row set across tenants was rejected as unsafe: FieldOption's
/// unique index is <c>(FieldVersionId, Key)</c> with no tenant component, its repository reads with
/// the tenant filter off, and the base repository updates by primary key with no tenant re-check --
/// so shared rows would put a cross-tenant write within reach.
/// </para>
///
/// <para>
/// <b>Provenance drives everything.</b> A row with a null <c>OptionSetItemId</c> is hand-authored and
/// is never touched. A row with a non-null one is owned by the set and is reconciled. Without that
/// column this class could not exist: it would have to guess, and guessing wrong either wipes an
/// admin's local additions or refuses to reconcile at all.
/// </para>
/// </summary>
public static class OptionSetMaterialiser
{
    /// <summary>
    /// Local option keys that would collide with an incoming set item's key.
    ///
    /// <para>
    /// <b>Why a collision is refused rather than worked around.</b> A materialised row takes its
    /// <c>Key</c> straight from the source item, unchanged. Prefixing it to carve out a namespace is
    /// not available: both <c>Key</c> columns cap at 100 characters, so any prefix would have to
    /// truncate long keys, and truncation manufactures exactly the collisions it was meant to
    /// prevent. Deriving the key positionally instead would be worse still -- a rebind would relabel
    /// a row in place while <c>ValueOptionId</c> kept resolving, silently changing what stored values
    /// mean.
    /// </para>
    ///
    /// <para>
    /// So the key passes through and a clash is surfaced. The admin renames their local option, which
    /// is a decision only they can make. The <c>(FieldVersionId, Key)</c> unique index would refuse
    /// the write anyway; this turns a <c>DbUpdateException</c> into an answer that names the
    /// offending keys.
    /// </para>
    /// </summary>
    public static IReadOnlyList<string> FindLocalKeyCollisions(
        IReadOnlyList<FieldOption> existing,
        IReadOnlyList<OptionSetItem> items
    )
    {
        var incoming = items.Select(i => i.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return existing
            .Where(o => o.OptionSetItemId is null)
            .Where(o => incoming.Contains(o.Key))
            .Select(o => o.Key)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Builds the reconcile plan. Caller must have already checked
    /// <see cref="FindLocalKeyCollisions"/> and refused if it returned anything -- this method
    /// assumes the keys are free and would otherwise produce a plan the database rejects.
    /// </summary>
    /// <param name="existing">
    /// Every <see cref="FieldOption"/> currently on the target field version, hand-authored and
    /// set-owned alike.
    /// </param>
    /// <param name="items">The source items, from the version being bound to.</param>
    /// <param name="fieldVersionId">The field version receiving the rows.</param>
    /// <param name="tenantId">
    /// The BINDING FIELD's tenant, never the set's. A platform set bound by a tenant's field
    /// materialises into that tenant's rows -- which is the whole mechanism by which copying keeps
    /// tenants isolated.
    /// </param>
    public static MaterialisationPlan Plan(
        IReadOnlyList<FieldOption> existing,
        IReadOnlyList<OptionSetItem> items,
        Guid fieldVersionId,
        Guid? tenantId
    )
    {
        var local = existing.Where(o => o.OptionSetItemId is null).ToList();
        var owned = existing.Where(o => o.OptionSetItemId is not null).ToList();

        // Keyed by source item, which is what survives a label change or a reorder. Keying by Key
        // would lose the row the moment an item's key was corrected in the set.
        var ownedByItem = owned
            .GroupBy(o => o.OptionSetItemId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        var toInsert = new List<FieldOption>();
        var toUpdate = new List<FieldOption>();
        var untouched = new List<FieldOption>();

        // Sort order is taken from the item's own ordering, not from the incoming list order, so a
        // caller passing items in an arbitrary order still produces a deterministic plan.
        var ordered = items
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.Key, StringComparer.Ordinal)
            .ToList();

        foreach (var item in ordered)
        {
            if (ownedByItem.TryGetValue(item.Id, out var row))
            {
                if (NeedsUpdate(row, item))
                {
                    Apply(row, item);
                    toUpdate.Add(row);
                }
                else
                {
                    untouched.Add(row);
                }

                continue;
            }

            var created = new FieldOption
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FieldVersionId = fieldVersionId,
                OptionSetItemId = item.Id,
                Key = item.Key,
            };
            Apply(created, item);
            toInsert.Add(created);
        }

        var incomingItemIds = ordered.Select(i => i.Id).ToHashSet();
        var toDeactivate = owned
            .Where(o => !incomingItemIds.Contains(o.OptionSetItemId!.Value))
            // Already deactivated rows are not re-deactivated, so a repeated rebind is a no-op.
            .Where(o => o.Status != FieldOptionStatus.Deactivated)
            .ToList();

        foreach (var row in toDeactivate)
        {
            // Deactivated, never Deleted. A stored value still points at this row and must stay
            // readable; FieldOptionStatus.Deleted requires an explicit remap-or-blank decision per
            // referencing value, which is not a thing a rebind may take on an admin's behalf.
            row.Status = FieldOptionStatus.Deactivated;
        }

        return new MaterialisationPlan(toInsert, toUpdate, toDeactivate, untouched, local.Count);
    }

    private static bool NeedsUpdate(FieldOption row, OptionSetItem item) =>
        !string.Equals(row.Key, item.Key, StringComparison.Ordinal)
        || !string.Equals(row.LabelEn, item.LabelEn, StringComparison.Ordinal)
        || !string.Equals(row.LabelAr, item.LabelAr, StringComparison.Ordinal)
        || !string.Equals(row.Color, item.Color, StringComparison.Ordinal)
        || !string.Equals(row.IconKey, item.IconKey, StringComparison.Ordinal)
        || row.SortOrder != item.SortOrder
        || row.Status != item.Status;

    /// <summary>
    /// Copies the item's presentation onto the row. Mutates in place for an existing row, so
    /// <c>Id</c> survives and every <c>ValueOptionId</c> referencing it keeps resolving -- a
    /// delete-and-recreate would orphan them.
    /// </summary>
    private static void Apply(FieldOption row, OptionSetItem item)
    {
        // Key is reassigned deliberately: an item's key can be corrected in the set, and the row is
        // identified by OptionSetItemId rather than by Key, so following the correction is right.
        row.Key = item.Key;
        row.LabelEn = item.LabelEn;
        row.LabelAr = item.LabelAr;
        row.Color = item.Color;
        row.IconKey = item.IconKey;
        row.SortOrder = item.SortOrder;
        row.Status = item.Status;
    }
}
