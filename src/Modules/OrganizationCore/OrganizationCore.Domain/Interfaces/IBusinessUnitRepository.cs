using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
/// BusinessUnit repository interface
/// </summary>
public interface IBusinessUnitRepository : IRepository<BusinessUnit, Guid>
{
    /// <summary>
    /// Get paginated list of businessUnits with optional search
    /// </summary>
    Task<(IReadOnlyList<BusinessUnit> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<BusinessUnit> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) => GetPagedAsync(page, pageSize, search, ct);

    /// <summary>
    /// Walks ParentBusinessUnitId links from <paramref name="startId"/> to the root, returning
    /// every ancestor id encountered (not including <paramref name="startId"/> itself). Used by
    /// the composition cycle guard: assigning a parent whose ancestor chain contains the business
    /// unit itself would create a cycle.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetAncestorIdsAsync(Guid startId, CancellationToken ct = default);

    /// <summary>
    /// True if any non-deleted Branch or child BusinessUnit still references this business unit.
    /// Soft-deleting a parent is an UPDATE (not a real DELETE), so the FK's OnDelete(Restrict)
    /// never fires and a child would otherwise be silently orphaned. Used to reject the delete
    /// instead.
    /// </summary>
    Task<bool> HasChildrenAsync(Guid businessUnitId, CancellationToken ct = default);
}
