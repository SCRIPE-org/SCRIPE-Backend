using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

using Entity = Entities.EntityFieldValueOption;

/// <summary>
/// EntityFieldValueOption repository interface (Wave 3.1 Task 8, rulings R1/R9.2).
/// The child table Task 3 shipped; this is its first reader/writer.
/// </summary>
public interface IEntityFieldValueOptionRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// Every child option row for a SET of parent EntityFieldValue ids, tracked
    /// (not AsNoTracking) -- SaveEntityCustomFieldValuesCommandHandler's dual-write
    /// diffs and mutates these rows in place on the same DbContext instance, same
    /// reasoning as IEntityFieldValueRepository.GetByOwnerAsync. Bulk, not
    /// per-definition: the command handler loops over every definition for one
    /// owner record in a single request, so this is loaded ONCE before that loop,
    /// keyed by the same existingEntityFieldValueIds set the loop already builds
    /// (only an EXISTING EntityFieldValue could have prior MultiSelect child rows --
    /// a brand-new row can't yet).
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByEntityFieldValueIdsAsync(
        IReadOnlyCollection<Guid> entityFieldValueIds,
        CancellationToken ct = default);
}
