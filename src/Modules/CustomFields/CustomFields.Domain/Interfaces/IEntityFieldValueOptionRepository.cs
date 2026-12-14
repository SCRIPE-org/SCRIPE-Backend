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
        CancellationToken ct = default
    );

    /// <summary>
    /// Selected option ids for a set of value rows, across all tenants, keyed by value id and in
    /// stored order (Wave 6 row 6.2).
    ///
    /// <para>
    /// The type-change job needs these because a MultiSelect's selections live in this table, not on
    /// the value row -- so converting away from MultiSelect without reading them would look at an empty
    /// selection and convert a populated field to nothing. Order is preserved because MultiSelect's
    /// stored read-order IS selection order.
    /// </para>
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<Guid>>> GetOptionIdsByValueIdsIgnoringTenantAsync(
        IReadOnlyCollection<Guid> entityFieldValueIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Loads all live child <see cref="EntityFieldValueOption"/> rows for the specified parent
    /// value identifiers across all tenants (no-tracking, chunked safely across providers).
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByEntityFieldValueIdsIgnoringTenantAsync(
        IReadOnlyCollection<Guid> entityFieldValueIds,
        CancellationToken ct = default
    );
}
