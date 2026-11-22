using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// OptionSetVersion repository interface (P-4). The immutable snapshot a
/// <see cref="FieldVersion"/> actually binds to.
/// </summary>
public interface IOptionSetVersionRepository : IRepository<OptionSetVersion, Guid>
{
    /// <summary>Every non-deleted version of one set, newest version number first.</summary>
    Task<IReadOnlyList<OptionSetVersion>> GetBySetIdAsync(
        Guid optionSetId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every non-deleted version of MANY sets, loaded once. What an admin list screen uses to show
    /// each set's published version without issuing a query per row.
    /// </summary>
    Task<IReadOnlyList<OptionSetVersion>> GetBySetIdsAsync(
        IReadOnlyCollection<Guid> optionSetIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every version of one set currently carrying <c>Published</c>, TRACKED so the publish handler
    /// can demote them in the same save as the promotion.
    ///
    /// <para>
    /// Returns a list rather than a single row on purpose. "Exactly one Published per set" is an
    /// invariant enforced procedurally by the publish handler, not by a database constraint -- same
    /// as <see cref="FieldVersion"/> -- so a repository that returned only one row would quietly
    /// leave a second Published version behind if the invariant had ever been broken, and the
    /// handler that exists to restore it would be the one thing unable to see the breach.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<OptionSetVersion>> GetPublishedBySetIdAsync(
        Guid optionSetId,
        CancellationToken ct = default
    );

    /// <summary>
    /// The highest version number ever assigned to this set, INCLUDING soft-deleted versions, or 0
    /// when the set has none.
    ///
    /// <para>
    /// Soft-deleted rows are counted deliberately: the unique index on
    /// <c>(OptionSetId, VersionNumber)</c> has no filter, so a soft-deleted v3 still occupies 3 and
    /// reissuing it would fail at SaveChanges. Version numbers are also quoted to admins and appear
    /// in exports, so reusing one would make two different item lists answer to the same name.
    /// </para>
    /// </summary>
    Task<int> GetMaxVersionNumberAsync(Guid optionSetId, CancellationToken ct = default);

    /// <summary>
    /// How many <see cref="FieldVersion"/> rows -- across EVERY tenant -- are still bound to any
    /// version of this set. What the delete path refuses on.
    ///
    /// <para>
    /// <b>Why this read lives on the OptionSet side.</b> It queries FieldVersions, so it would
    /// naturally belong on <c>IFieldVersionRepository</c>. It is here instead because the binding is
    /// an option-set concern in both directions and this keeps every P-4 read in one place; the
    /// FieldVersion repository has no other reason to know option sets exist.
    /// </para>
    ///
    /// <para>
    /// <b>Query filters are ignored, and that is the whole point.</b> A platform-owned set
    /// (<c>TenantId == null</c>) can be bound by any tenant's field. A tenant-filtered count would
    /// return zero for a Super Admin -- whose ambient tenant is null -- and the delete would proceed,
    /// leaving every one of those tenants' fields pointing at a version that no longer resolves.
    /// </para>
    /// </summary>
    Task<int> CountBoundFieldVersionsIgnoringTenantAsync(
        Guid optionSetId,
        CancellationToken ct = default
    );
}
