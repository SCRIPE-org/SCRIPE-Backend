using Identity.Domain.Entities;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Server-sorted paginated role queries for <see cref="RoleRepository"/>.
/// </summary>
public partial class RoleRepository
{
    /// <summary>
    /// Retrieves a paginated list of roles filtered by tenant scope and search text.
    /// </summary>
    public Task<(IReadOnlyList<Role> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId = null,
        string? search = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool strictTenantFilter = false,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            tenantId,
            search,
            accessibleTenantIds,
            strictTenantFilter,
            sortBy: null,
            sortDirection: null,
            ct
        );

    /// <summary>
    /// Retrieves a paginated, server-sorted list of roles filtered by tenant scope and search text.
    /// </summary>
    public async Task<(IReadOnlyList<Role> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? tenantId,
        string? search,
        IReadOnlyList<Guid>? accessibleTenantIds,
        bool strictTenantFilter,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = AsNoTrackingIgnoreFilters()
            .Where(r => !r.IsDeleted)
            .AsSplitQuery() // Prevent Cartesian explosion with multiple collection includes
            .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
            .Include(r => r.UserGroupRoles)
                .ThenInclude(ugr => ugr.UserGroup)
            .AsQueryable();

        if (strictTenantFilter)
        {
            query = query.Where(r => r.TenantId == tenantId);
        }
        else
        {
            if (accessibleTenantIds != null)
            {
                query = query.Where(r =>
                    r.TenantId.HasValue && accessibleTenantIds.Contains(r.TenantId.Value)
                );
            }
            else if (!tenantId.HasValue)
            {
                query = query.Where(r => r.TenantId == null);
            }

            if (tenantId.HasValue)
            {
                query = query.Where(r => r.TenantId == tenantId);
            }
        }

        if (!string.IsNullOrEmpty(search))
            query = query.Where(new RoleSearchSpec(search));

        var totalCount = await query.CountAsync(ct);

        var items = await ApplySort(query, sortBy, sortDirection)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    private static IOrderedQueryable<Role> ApplySort(
        IQueryable<Role> query,
        string? sortBy,
        string? sortDirection
    )
    {
        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        return (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "name" or "nameen" => descending
                ? query.OrderByDescending(r => r.NameEn).ThenBy(r => r.Id)
                : query.OrderBy(r => r.NameEn).ThenBy(r => r.Id),
            "namear" => descending
                ? query.OrderByDescending(r => r.NameAr).ThenBy(r => r.Id)
                : query.OrderBy(r => r.NameAr).ThenBy(r => r.Id),
            "code" => descending
                ? query.OrderByDescending(r => r.Code).ThenBy(r => r.Id)
                : query.OrderBy(r => r.Code).ThenBy(r => r.Id),
            "description" or "descriptionen" => descending
                ? query.OrderByDescending(r => r.DescriptionEn).ThenBy(r => r.Id)
                : query.OrderBy(r => r.DescriptionEn).ThenBy(r => r.Id),
            "descriptionar" => descending
                ? query.OrderByDescending(r => r.DescriptionAr).ThenBy(r => r.Id)
                : query.OrderBy(r => r.DescriptionAr).ThenBy(r => r.Id),
            "priority" => descending
                ? query.OrderByDescending(r => r.Priority).ThenBy(r => r.Id)
                : query.OrderBy(r => r.Priority).ThenBy(r => r.Id),
            "issystem" => descending
                ? query.OrderByDescending(r => r.IsSystem).ThenBy(r => r.Id)
                : query.OrderBy(r => r.IsSystem).ThenBy(r => r.Id),
            "isactive" or "status" => descending
                ? query.OrderByDescending(r => r.IsActive).ThenBy(r => r.Id)
                : query.OrderBy(r => r.IsActive).ThenBy(r => r.Id),
            "createdat" => descending
                ? query.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.Id)
                : query.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id),
            _ => query.OrderBy(r => r.Priority).ThenBy(r => r.NameEn).ThenBy(r => r.Id),
        };
    }
}
