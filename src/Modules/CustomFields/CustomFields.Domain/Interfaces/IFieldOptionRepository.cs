using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// FieldOption repository interface (Wave 1 Step 1.2/1.3, design spec §8).
/// </summary>
public interface IFieldOptionRepository : IRepository<FieldOption, Guid>
{
    /// <summary>
    /// Every FieldOption whose FieldVersionId is in the given set, across
    /// ALL tenants. FieldOption's only index is (FieldVersionId, Key) --
    /// LabelEn is unindexed, so label matching happens in-process against
    /// this bulk-loaded set, never as a per-label query. Loaded ONCE per
    /// caller, same reasoning as IFieldVersionRepository.GetByDefinitionIdsAsync.
    /// </summary>
    Task<IReadOnlyList<FieldOption>> GetByVersionIdsAsync(
        IReadOnlyCollection<Guid> fieldVersionIds,
        CancellationToken ct = default);
}
