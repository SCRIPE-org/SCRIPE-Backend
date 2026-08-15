using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
/// Department repository interface
/// </summary>
public interface IDepartmentRepository : IRepository<Department, Guid>
{
    /// <summary>
    /// Get paginated list of departments with optional search
    /// </summary>
    Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedAsync(
          int page,
          int pageSize,
          string? search = null,
          CancellationToken ct = default);

    /// <summary>
    /// Walks ParentDepartmentId links from <paramref name="startId"/> to the root, returning
    /// every ancestor id encountered (not including <paramref name="startId"/> itself). Used by
    /// the composition cycle guard: assigning a parent whose ancestor chain contains the
    /// department itself would create a cycle.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetAncestorIdsAsync(Guid startId, CancellationToken ct = default);

    /// <summary>
    /// True if any non-deleted Team or child Department still references this department.
    /// Soft-deleting a parent is an UPDATE (not a real DELETE), so the FK's OnDelete(Restrict)
    /// never fires and a child would otherwise be silently orphaned. Used to reject the delete
    /// instead.
    /// </summary>
    Task<bool> HasChildrenAsync(Guid departmentId, CancellationToken ct = default);
}