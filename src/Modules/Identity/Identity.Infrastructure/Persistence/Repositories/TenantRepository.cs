using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository for managing <see cref="Tenant"/> entities and hierarchy queries.
/// </summary>
public partial class TenantRepository : Repository<Tenant, Guid>, ITenantRepository
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TenantRepository"/> class.
    /// </summary>
    public TenantRepository(IdentityDbContext context)
        : base(context) { }

    /// <summary>
    /// Retrieves a tenant by normalized uppercase code without change tracking.
    /// </summary>
    public async Task<Tenant?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        var normalizedCode = code.ToUpperInvariant();
        return await AsNoTracking().FirstOrDefaultAsync(t => t.Code == normalizedCode, ct);
    }

    /// <summary>
    /// Retrieves a tracked tenant with its associated settings, bypassing ambient tenant filters.
    /// </summary>
    public async Task<Tenant?> GetByIdWithSettingsAsync(Guid id, CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .Include(t => t.Settings)
            .FirstOrDefaultAsync(t => t.Id == id, ct);
    }

    /// <summary>
    /// Checks whether a normalized tenant code already exists, optionally excluding a tenant ID.
    /// </summary>
    public async Task<bool> CodeExistsAsync(
        string code,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        var normalizedCode = code.ToUpperInvariant();
        return await AsNoTracking()
            .AnyAsync(
                t => t.Code == normalizedCode && (!excludeId.HasValue || t.Id != excludeId.Value),
                ct
            );
    }

    /// <summary>
    /// Retrieves direct child tenants of the specified parent without change tracking.
    /// </summary>
    public async Task<IReadOnlyList<Tenant>> GetChildrenAsync(
        Guid parentId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(new TenantByParentSpec(parentId))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves all ancestor tenants along the specified tenant's hierarchy path.
    /// </summary>
    public async Task<IReadOnlyList<Tenant>> GetHierarchyAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var tenant = await GetByIdAsync(tenantId, ct);
        if (tenant == null)
            return [];

        var ancestorIds = tenant
            .HierarchyPath.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Where(id => Guid.TryParse(id, out _) && id != tenantId.ToString())
            .Select(Guid.Parse)
            .ToList();

        return await AsNoTracking().Where(new ByIdsSpec<Tenant>(ancestorIds)).ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves all tenants whose hierarchy path falls under the specified root tenant.
    /// </summary>
    public async Task<IReadOnlyList<Tenant>> GetSubtreeAsync(
        Guid rootTenantId,
        CancellationToken ct = default
    )
    {
        var root = await GetByIdAsync(rootTenantId, ct);
        if (root == null)
            return [];

        return await AsNoTracking()
            .Where(t => t.HierarchyPath.Contains($"/{rootTenantId}/"))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves a paginated list of tenants with optional parent, search, and accessibility filters.
    /// </summary>
    public async Task<(IReadOnlyList<Tenant> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? parentTenantId = null,
        string? search = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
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

        var items = await query
            .OrderBy(t => t.HierarchyLevel)
            .ThenBy(t => t.Name)
            .ThenBy(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <summary>
    /// Searches active, non-suspended customer tenants for commercial onboarding and lookup consumers.
    /// </summary>
    public async Task<IReadOnlyList<Tenant>> SearchCustomerTenantsAsync(
        string? search,
        int maxResults = 50,
        CancellationToken ct = default
    )
    {
        var boundedMax = Math.Clamp(maxResults, 1, 100);
        var query = AsNoTrackingIgnoreFilters()
            .Where(t =>
                !t.IsDeleted && t.IsActive && !t.IsSuspended && t.Kind == TenantKind.Customer
            );

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(t =>
                t.Name.ToLower().Contains(term)
                || (t.Code != null && t.Code.ToLower().Contains(term))
                || (t.Description != null && t.Description.ToLower().Contains(term))
            );
        }

        return await query
            .OrderBy(t => t.HierarchyLevel)
            .ThenBy(t => t.Name)
            .ThenBy(t => t.Id)
            .Take(boundedMax)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Resolves the default tenant ID for platform superadmin fallback, preferring an active
    /// non-suspended customer tenant before falling back to any active non-suspended tenant.
    /// </summary>
    public async Task<Guid?> GetDefaultCatalogTenantIdAsync(CancellationToken ct = default)
    {
        var baseQuery = AsNoTrackingIgnoreFilters()
            .Where(t => !t.IsDeleted && t.IsActive && !t.IsSuspended);

        var customerId = await baseQuery
            .Where(t => t.Kind == TenantKind.Customer)
            .OrderBy(t => t.HierarchyLevel)
            .ThenBy(t => t.Name)
            .ThenBy(t => t.Id)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(ct);

        if (customerId.HasValue)
            return customerId;

        return await baseQuery
            .OrderBy(t => t.HierarchyLevel)
            .ThenBy(t => t.Name)
            .ThenBy(t => t.Id)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task<Tenant?> GetByIdWithSettingsReadOnlyAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Include(t => t.Settings)
            .Where(t => !t.IsDeleted && t.Id == id)
            .FirstOrDefaultAsync(ct);
    }
}
