using Core.Domain.Specifications;
using Identity.Domain.Entities;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Paginated listing, lookup queries, counts, and protected-user lookups for <see cref="UserRepository"/>.
/// </summary>
public partial class UserRepository
{
    /// <summary>
    /// Retrieves a paginated list of operators filtered by tenant scope, search text, and status.
    /// </summary>
    public async Task<(
        IReadOnlyList<global::Identity.Domain.Entities.User> Items,
        int TotalCount
    )> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool systemUsersOnly = false,
        CancellationToken ct = default,
        IReadOnlyList<string>? emailSearchAliases = null
    )
    {
        var query = AsNoTrackingIgnoreFilters()
            .AsSplitQuery()
            .Include(a => a.Tenant)
            .Include(a => a.UserRoles)
                .ThenInclude(ar => ar.Role)
            .Include(a => a.UserRoles)
                .ThenInclude(ar => ar.Tenant)
            .Include(a => a.UserGroupMemberships)
                .ThenInclude(aug => aug.UserGroup)
            .AsQueryable();

        if (systemUsersOnly)
        {
            query = query.Where(new SystemUserSpec());
        }
        else if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return (Array.Empty<global::Identity.Domain.Entities.User>(), 0);

            query = query.Where(new UserByTenantScopeSpec(accessibleTenantIds));
        }
        else
        {
            query = query.Where(a => a.TenantId == null);
        }

        if (!string.IsNullOrEmpty(search))
            query = query.Where(new UserSearchSpec(search, emailSearchAliases));

        if (isActive.HasValue)
            query = query.Where(new UserStatusSpec(isActive.Value));

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <summary>
    /// Retrieves an operator by ID within the resolved accessible tenant scope without tracking.
    /// </summary>
    public async Task<global::Identity.Domain.Entities.User?> GetLookupByIdAsync(
        Guid userId,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    )
    {
        var query = ApplyLookupTenantScope(
            AsNoTrackingIgnoreFilters(),
            accessibleTenantIds,
            out var isEmpty
        );
        if (isEmpty)
        {
            return null;
        }

        return await query.FirstOrDefaultAsync(user => user.Id == userId, ct);
    }

    /// <summary>
    /// Resolves operators matching any supplied email or username natural keys within accessible tenants.
    /// </summary>
    public async Task<
        IReadOnlyList<global::Identity.Domain.Entities.User>
    > GetLookupByNaturalKeysAsync(
        IReadOnlyList<string> naturalKeys,
        IReadOnlyList<Guid>? accessibleTenantIds,
        CancellationToken ct = default
    )
    {
        if (naturalKeys.Count == 0)
            return [];

        var lowered = naturalKeys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (lowered.Count == 0)
            return [];

        var query = ApplyLookupTenantScope(
            AsNoTrackingIgnoreFilters(),
            accessibleTenantIds,
            out var isEmpty
        );
        if (isEmpty)
        {
            return [];
        }

        return await query
            .Where(user =>
                lowered.Contains(user.Email.ToLower())
                || lowered.Contains(user.Username.ToLower())
            )
            .ToListAsync(ct);
    }

    /// <summary>
    /// Searches active operators by username within the current caller's strict tenant or platform boundary.
    /// </summary>
    public async Task<IReadOnlyList<global::Identity.Domain.Entities.User>> SearchByUsernameAsync(
        string query,
        int maxResults = 10,
        CancellationToken ct = default
    )
    {
        var spec = new UserStatusSpec(true).And(new UserSearchSpec(query));
        var scoped = AsNoTracking().Where(spec);

        if (_currentUser.TenantId.HasValue)
        {
            var tenantId = _currentUser.TenantId.Value;
            scoped = scoped.Where(a => a.TenantId == tenantId);
        }
        else
        {
            scoped = scoped.Where(a => a.TenantId == null);
        }

        return await scoped.OrderBy(a => a.Username).Take(maxResults).ToListAsync(ct);
    }

    /// <summary>
    /// Counts operators matching the optional status and tenant-scope filters without loading entities.
    /// </summary>
    public async Task<int> CountAsync(
        bool? isActive = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool systemUsersOnly = false,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters();

        if (systemUsersOnly)
        {
            query = query.Where(new SystemUserSpec());
        }
        else if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return 0;
            query = query.Where(new UserByTenantScopeSpec(accessibleTenantIds));
        }
        else
        {
            query = query.Where(a => a.TenantId == null);
        }

        if (isActive.HasValue)
            query = query.Where(new UserStatusSpec(isActive.Value));

        return await query.CountAsync(ct);
    }

    /// <summary>
    /// Counts active operators belonging to a specific tenant bypassing ambient filters.
    /// </summary>
    public async Task<int> CountByTenantIdAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && !a.IsDeleted)
            .CountAsync(ct);
    }

    /// <summary>
    /// Counts platform super-useristrators bypassing ambient tenant filters.
    /// </summary>
    public async Task<int> CountSystemUsersAsync(CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(new SystemUserSpec())
            .CountAsync(ct);
    }

    /// <summary>
    /// Retrieves the single protected guardian operator for a tenant scope (or platform when null).
    /// </summary>
    public async Task<global::Identity.Domain.Entities.User?> GetProtectedUserAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .FirstOrDefaultAsync(a => a.TenantId == tenantId && a.IsProtected, ct);
    }

    private static IQueryable<global::Identity.Domain.Entities.User> ApplyLookupTenantScope(
        IQueryable<global::Identity.Domain.Entities.User> query,
        IReadOnlyList<Guid>? accessibleTenantIds,
        out bool isEmpty
    )
    {
        if (accessibleTenantIds is null)
        {
            isEmpty = false;
            return query.Where(user => user.TenantId == null);
        }

        if (accessibleTenantIds.Count == 0)
        {
            isEmpty = true;
            return query;
        }

        isEmpty = false;
        return query.Where(new UserByTenantScopeSpec(accessibleTenantIds));
    }
}
