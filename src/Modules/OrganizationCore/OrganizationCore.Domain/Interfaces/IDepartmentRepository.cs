using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Interfaces;

/// <summary>
/// Department repository interface
/// </summary>
public interface IDepartmentRepository : IRepository<Department, Guid>
{
    /// <summary>
    /// Get paginated list of departments with optional search, branch filter, and status filter
    /// </summary>
    Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? branchId = null,
        bool? isActive = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// FLS-filtered overload of <see cref="GetPagedAsync"/> excluding restricted search columns.
    /// </summary>
    Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedFilteredAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        bool? isActive,
        bool includeName,
        bool includeNameEn,
        bool includeNameAr,
        bool includeCode,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<Guid>?> GetDistinctBranchIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>?>(null);

    Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedByBranchesAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> allowedBranchIds,
        bool? isActive,
        bool includeName,
        bool includeNameEn,
        bool includeNameAr,
        bool includeCode,
        CancellationToken ct = default
    ) =>
        GetPagedFilteredAsync(
            page,
            pageSize,
            search,
            null,
            isActive,
            includeName,
            includeNameEn,
            includeNameAr,
            includeCode,
            ct
        );

    Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        bool? isActive,
        bool includeName,
        bool includeNameEn,
        bool includeNameAr,
        bool includeCode,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        allowedBranchIds is not null
            ? GetPagedByBranchesAsync(
                page,
                pageSize,
                search,
                allowedBranchIds,
                isActive,
                includeName,
                includeNameEn,
                includeNameAr,
                includeCode,
                ct
            )
        : (
            !string.IsNullOrWhiteSpace(search)
            && (!includeName || !includeNameEn || !includeNameAr || !includeCode)
        )
            ? GetPagedFilteredAsync(
                page,
                pageSize,
                search,
                branchId,
                isActive,
                includeName,
                includeNameEn,
                includeNameAr,
                includeCode,
                ct
            )
        : GetPagedAsync(page, pageSize, search, branchId, isActive, ct);

    /// <summary>
    /// Get a non-deleted department by ID with Branch and ParentDepartment navigation properties loaded (read-only).
    /// </summary>
    Task<Department?> GetDetailedByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Checks whether any department in the tenant already uses the normalized code (including soft-deleted rows
    /// to prevent database unique index collisions).
    /// </summary>
    Task<bool> ExistsByCodeAsync(
        Guid tenantId,
        string normalizedCode,
        Guid? excludeDepartmentId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Checks whether any non-deleted department in the same branch uses the given English or Arabic name
    /// (case-insensitive).
    /// </summary>
    Task<bool> ExistsByNameInBranchAsync(
        Guid tenantId,
        Guid branchId,
        string nameEn,
        string nameAr,
        Guid? excludeDepartmentId = null,
        CancellationToken ct = default
    );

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

    /// <summary>
    /// Fetches non-deleted departments matching <paramref name="departmentIds"/> within <paramref name="tenantId"/> in one batched query.
    /// </summary>
    async Task<IReadOnlyList<Department>> GetByIdsAsync(
        Guid tenantId,
        IEnumerable<Guid> departmentIds,
        CancellationToken ct = default
    )
    {
        var list = new List<Department>();
        foreach (var id in departmentIds.Distinct())
        {
            var item = await GetByIdAsync(id, ct);
            if (item is not null && !item.IsDeleted && item.TenantId == tenantId)
            {
                list.Add(item);
            }
        }
        return list;
    }
}
