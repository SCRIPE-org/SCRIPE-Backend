using Core.Domain.Specifications;
using Identity.Domain.Entities;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Server-sorted paginated tenant queries for <see cref="TenantRepository"/>.
/// </summary>
public partial class TenantRepository
{
    /// <summary>
    /// Retrieves a paginated list of tenants with optional parent, search, and accessibility filters.
    /// </summary>
    public Task<(IReadOnlyList<Tenant> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? parentTenantId = null,
        string? search = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            parentTenantId,
            search,
            accessibleTenantIds,
            sortBy: null,
            sortDirection: null,
            ct
        );

    /// <summary>
    /// Retrieves a paginated, server-sorted list of tenants with optional parent, search, and accessibility filters.
    /// </summary>
    public async Task<(IReadOnlyList<Tenant> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? parentTenantId,
        string? search,
        IReadOnlyList<Guid>? accessibleTenantIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = AsNoTrackingIgnoreFilters()
            .Include(t => t.ParentTenant)
            .Where(new NotDeletedSpec<Tenant>());

        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
            {
                return (Array.Empty<Tenant>(), 0);
            }

            query = query.Where(new TenantAccessibleSpec(accessibleTenantIds));
        }

        if (parentTenantId.HasValue)
        {
            query = query.Where(new TenantByParentSpec(parentTenantId));
        }

        if (!string.IsNullOrEmpty(search))
            query = query.Where(new TenantSearchSpec(search));

        var totalCount = await query.CountAsync(ct);

        var items = await ApplySort(query, sortBy, sortDirection)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    private static IOrderedQueryable<Tenant> ApplySort(
        IQueryable<Tenant> query,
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
            "name" => descending
                ? query.OrderByDescending(t => t.Name).ThenBy(t => t.Id)
                : query.OrderBy(t => t.Name).ThenBy(t => t.Id),
            "code" => descending
                ? query.OrderByDescending(t => t.Code).ThenBy(t => t.Id)
                : query.OrderBy(t => t.Code).ThenBy(t => t.Id),
            "hierarchylevel" or "level" => descending
                ? query.OrderByDescending(t => t.HierarchyLevel).ThenBy(t => t.Id)
                : query.OrderBy(t => t.HierarchyLevel).ThenBy(t => t.Id),
            "kind" or "tenantkind" => descending
                ? query.OrderByDescending(t => t.Kind).ThenBy(t => t.Id)
                : query.OrderBy(t => t.Kind).ThenBy(t => t.Id),
            "isactive" or "status" => descending
                ? query.OrderByDescending(t => t.IsActive).ThenBy(t => t.Id)
                : query.OrderBy(t => t.IsActive).ThenBy(t => t.Id),
            "issuspended" => descending
                ? query.OrderByDescending(t => t.IsSuspended).ThenBy(t => t.Id)
                : query.OrderBy(t => t.IsSuspended).ThenBy(t => t.Id),
            "editionname" => descending
                ? query.OrderByDescending(t => t.EditionName).ThenBy(t => t.Id)
                : query.OrderBy(t => t.EditionName).ThenBy(t => t.Id),
            "countrycode" => descending
                ? query.OrderByDescending(t => t.CountryCode).ThenBy(t => t.Id)
                : query.OrderBy(t => t.CountryCode).ThenBy(t => t.Id),
            "parenttenantname" => descending
                ? query
                    .OrderByDescending(t =>
                        t.ParentTenant != null ? t.ParentTenant.Name : string.Empty
                    )
                    .ThenBy(t => t.Id)
                : query
                    .OrderBy(t => t.ParentTenant != null ? t.ParentTenant.Name : string.Empty)
                    .ThenBy(t => t.Id),
            "createdat" => descending
                ? query.OrderByDescending(t => t.CreatedAt).ThenBy(t => t.Id)
                : query.OrderBy(t => t.CreatedAt).ThenBy(t => t.Id),
            _ => query.OrderBy(t => t.HierarchyLevel).ThenBy(t => t.Name).ThenBy(t => t.Id),
        };
    }
}
