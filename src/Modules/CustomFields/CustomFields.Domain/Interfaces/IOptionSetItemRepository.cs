using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// OptionSetItem repository interface (P-4). The source rows a bound
/// <see cref="FieldVersion"/>'s <see cref="FieldOption"/> rows are materialised FROM.
/// </summary>
public interface IOptionSetItemRepository : IRepository<OptionSetItem, Guid>
{
    /// <summary>
    /// Every non-deleted item of one version, ordered by SortOrder then Key -- the same ordering
    /// the application-side materialiser re-derives, so a plan built from this list is
    /// deterministic whatever the provider returns.
    /// </summary>
    Task<IReadOnlyList<OptionSetItem>> GetByVersionIdAsync(
        Guid optionSetVersionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every non-deleted item across MANY versions, loaded once. What the detail read uses to show
    /// each version's item count without a query per version.
    /// </summary>
    Task<IReadOnlyList<OptionSetItem>> GetByVersionIdsAsync(
        IReadOnlyCollection<Guid> optionSetVersionIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every item of one version INCLUDING soft-deleted ones, TRACKED.
    ///
    /// <para>
    /// The Draft-edit path needs this and cannot work without it. The unique index on
    /// <c>(OptionSetVersionId, Key)</c> has no filter, so a soft-deleted row still occupies its key:
    /// an edit that removes "u18" and a later edit that adds it back would insert a second row with
    /// the same key and fail at SaveChanges. Seeing the deleted row lets the edit resurrect it
    /// instead.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<OptionSetItem>> GetByVersionIdIncludingDeletedAsync(
        Guid optionSetVersionId,
        CancellationToken ct = default
    );
}
