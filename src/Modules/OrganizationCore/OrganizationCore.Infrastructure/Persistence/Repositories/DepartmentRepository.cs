using Core.Application.Common;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Domain.Specifications;
using OrganizationCore.Infrastructure.Persistence;

namespace OrganizationCore.Infrastructure.Persistence.Repositories;

/// <summary>
/// Department repository implementation
/// </summary>
public class DepartmentRepository : Repository<Department, Guid>, IDepartmentRepository
{
    public DepartmentRepository(OrganizationCoreDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? branchId = null,
        bool? isActive = null,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            branchId,
            allowedBranchIds: null,
            isActive,
            includeName: true,
            includeNameEn: true,
            includeNameAr: true,
            includeCode: true,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedFilteredAsync(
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
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            branchId,
            allowedBranchIds: null,
            isActive,
            includeName,
            includeNameEn,
            includeNameAr,
            includeCode,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public async Task<IReadOnlyList<Guid>?> GetDistinctBranchIdsAsync(
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(new NotDeletedSpec<Department>())
            .Select(d => d.BranchId)
            .Distinct()
            .ToListAsync(ct);

    public Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedByBranchesAsync(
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
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            branchId: null,
            allowedBranchIds,
            isActive,
            includeName,
            includeNameEn,
            includeNameAr,
            includeCode,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedSortedAsync(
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
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            branchId,
            allowedBranchIds,
            isActive,
            includeName,
            includeNameEn,
            includeNameAr,
            includeCode,
            sortBy,
            sortDirection,
            ct
        );

    private async Task<(IReadOnlyList<Department> Items, int TotalCount)> GetPagedCoreAsync(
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
        CancellationToken ct
    )
    {
        // Clamp paging before Skip/Take. The controller only caps the upper bound of
        // pageSize; an unclamped page<=0 (negative OFFSET) or pageSize<=0 (invalid Take)
        // is rejected by SQL Server/PostgreSQL/Oracle and would surface as a 500.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;

        var query = AsNoTracking()
            .Include(d => d.BranchNavigation)
            .Include(d => d.ParentDepartmentNavigation)
            .Where(new NotDeletedSpec<Department>());

        if (branchId.HasValue)
        {
            query = query.Where(d => d.BranchId == branchId.Value);
        }
        else if (allowedBranchIds is not null)
        {
            if (allowedBranchIds.Count == 0)
            {
                return (Array.Empty<Department>(), 0);
            }

            query = query.Where(d => allowedBranchIds.Contains(d.BranchId));
        }

        if (isActive.HasValue)
        {
            query = query.Where(d => d.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(
                new DepartmentSearchSpec(
                    search,
                    includeName,
                    includeNameEn,
                    includeNameAr,
                    includeCode
                )
            );
        }

        var totalCount = await query.CountAsync(ct);

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<Department> ordered = SortCriteriaHelper.NormalizeKey(sortBy) switch
        {
            "code" => descending
                ? query.OrderByDescending(e => e.Code)
                : query.OrderBy(e => e.Code),
            "name" => descending
                ? query.OrderByDescending(e => e.Name)
                : query.OrderBy(e => e.Name),
            "nameen" => descending
                ? query.OrderByDescending(e => e.NameEn)
                : query.OrderBy(e => e.NameEn),
            "namear" => descending
                ? query.OrderByDescending(e => e.NameAr)
                : query.OrderBy(e => e.NameAr),
            "isactive" => descending
                ? query.OrderByDescending(e => e.IsActive)
                : query.OrderBy(e => e.IsActive),
            "createdat" => descending
                ? query.OrderByDescending(e => e.CreatedAt)
                : query.OrderBy(e => e.CreatedAt),
            _ => query.OrderByDescending(e => e.CreatedAt),
        };

        var items = await ordered
            .ThenBy(e => e.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<Department?> GetDetailedByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Include(d => d.BranchNavigation)
            .Include(d => d.ParentDepartmentNavigation)
            .Where(e => !e.IsDeleted)
            .FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public async Task<bool> ExistsByCodeAsync(
        Guid tenantId,
        string normalizedCode,
        Guid? excludeDepartmentId = null,
        CancellationToken ct = default
    )
    {
        var codeUpper = normalizedCode.Trim().ToUpperInvariant();
        return await Context
            .Set<Department>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                d =>
                    d.TenantId == tenantId
                    && d.Code.ToUpper() == codeUpper
                    && (!excludeDepartmentId.HasValue || d.Id != excludeDepartmentId.Value),
                ct
            );
    }

    public async Task<bool> ExistsByNameInBranchAsync(
        Guid tenantId,
        Guid branchId,
        string nameEn,
        string nameAr,
        Guid? excludeDepartmentId = null,
        CancellationToken ct = default
    )
    {
        var normalizedEn = nameEn.Trim().ToLowerInvariant();
        var normalizedAr = nameAr.Trim().ToLowerInvariant();

        return await Context
            .Set<Department>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.TenantId == tenantId && d.BranchId == branchId && !d.IsDeleted)
            .Where(d => !excludeDepartmentId.HasValue || d.Id != excludeDepartmentId.Value)
            .AnyAsync(
                d =>
                    (
                        normalizedEn.Length > 0
                        && (d.NameEn.ToLower() == normalizedEn || d.Name.ToLower() == normalizedEn)
                    )
                    || (
                        normalizedAr.Length > 0
                        && (d.NameAr.ToLower() == normalizedAr || d.Name.ToLower() == normalizedAr)
                    ),
                ct
            );
    }

    public async Task<IReadOnlyList<Guid>> GetAncestorIdsAsync(
        Guid startId,
        CancellationToken ct = default
    )
    {
        var ancestors = new List<Guid>();
        var currentId = (Guid?)startId;
        // Bounded by a generous depth cap rather than an unconditional loop: a corrupt/cyclic
        // chain already in the store must never hang this walk.
        for (var depth = 0; depth < 1000; depth++)
        {
            var parentId = await AsNoTracking()
                .Where(e => e.Id == currentId!.Value)
                .Select(e => e.ParentDepartmentId)
                .FirstOrDefaultAsync(ct);

            if (!parentId.HasValue)
            {
                break;
            }

            ancestors.Add(parentId.Value);
            currentId = parentId;
        }

        return ancestors;
    }

    public async Task<bool> HasChildrenAsync(Guid departmentId, CancellationToken ct = default)
    {
        var hasChildDepartments = await AsNoTracking()
            .AnyAsync(e => e.ParentDepartmentId == departmentId, ct);
        if (hasChildDepartments)
        {
            return true;
        }

        return await Context
            .Set<Team>()
            .AnyAsync(e => e.DepartmentId == departmentId && !e.IsDeleted, ct);
    }

    public async Task<IReadOnlyList<Department>> GetByIdsAsync(
        Guid tenantId,
        IEnumerable<Guid> departmentIds,
        CancellationToken ct = default
    )
    {
        var ids = departmentIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0 || tenantId == Guid.Empty)
        {
            return Array.Empty<Department>();
        }

        var results = new List<Department>(ids.Count);
        foreach (var batch in ids.Chunk(500))
        {
            var chunkRows = await Context
                .Set<Department>()
                .AsNoTracking()
                .Where(d => batch.Contains(d.Id) && d.TenantId == tenantId && !d.IsDeleted)
                .ToListAsync(ct);
            results.AddRange(chunkRows);
        }

        return results;
    }
}
