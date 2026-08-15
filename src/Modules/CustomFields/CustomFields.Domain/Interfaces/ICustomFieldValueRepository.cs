using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

using Entity = Entities.CustomFieldValue;

/// <summary>
/// CustomFieldValue repository interface.
/// </summary>
public interface ICustomFieldValueRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// All stored values for one owner record, tracked (not AsNoTracking) --
    /// SaveEntityCustomFieldValuesCommandHandler mutates these rows in place
    /// on the same DbContext instance rather than calling Update() explicitly.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByOwnerAsync(
        string entityTypeKey,
        Guid ownerId,
        CancellationToken ct = default);

    /// <summary>
    /// All stored values for a page's worth of owner records in one query --
    /// backs the table-columns bulk read (one call per page, not one per row).
    /// AsNoTracking-equivalent read; callers group by OwnerEntityId themselves,
    /// same TenantId-wins-over-global convention as GetByOwnerAsync's caller.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetByOwnersAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken ct = default);
}
