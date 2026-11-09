using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Tenant Repository component within the identity, billing, or system layers.
/// </summary>
public class TenantRepository : Repository<Tenant, Guid>, ITenantRepository
{
    public TenantRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<Tenant?> GetByCodeAsync(string code, CancellationToken ct = default)
    {
        // Normalize to uppercase — codes are stored as uppercase; caller may pass any casing
        // (e.g. ?_tenant=acme on dev localhost → should resolve same as ACME).
        var normalizedCode = code.ToUpperInvariant();
        return await AsNoTracking().FirstOrDefaultAsync(t => t.Code == normalizedCode, ct);
    }

    public async Task<Tenant?> GetByIdWithSettingsAsync(Guid id, CancellationToken ct = default)
    {
        return await DbSet
            .IgnoreQueryFilters()
            .Include(t => t.Settings)
            .FirstOrDefaultAsync(t => t.Id == id, ct);
    }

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

    public async Task<IReadOnlyList<Tenant>> GetChildrenAsync(
        Guid parentId,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(new TenantByParentSpec(parentId))
            .ToListAsync(ct);
    }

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

    public async Task<IReadOnlyList<Tenant>> GetSubtreeAsync(
        Guid rootTenantId,
        CancellationToken ct = default
    )
    {
        var root = await GetByIdAsync(rootTenantId, ct);
        if (root == null)
            return [];

        // Return all tenants where HierarchyPath starts with root's path
        // HierarchyPath format: "rootId/childId/grandchildId"
        // Or if simple slash separated: search for path containing rootId
        // Assuming typical path: "root/" or "parent/child/"
        // We know HasIndex(t => t.HierarchyPath) exists.

        return await AsNoTracking()
            .Where(t => t.HierarchyPath.Contains($"/{rootTenantId}/"))
            .ToListAsync(ct);
    }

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

        // Apply tenant filtering if specified
        // accessibleTenantIds = null means no restriction (super admin)
        // accessibleTenantIds = empty means no access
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
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<Tenant>> GetDescendantsAsync(
        string hierarchyPath,
        CancellationToken ct = default
    )
    {
        // Get all tenants whose HierarchyPath starts with the given path (excluding the parent itself)
        return await AsNoTracking()
            .Where(t =>
                !t.IsDeleted
                && t.HierarchyPath.StartsWith(hierarchyPath)
                && t.HierarchyPath != hierarchyPath
            )
            .ToListAsync(ct);
    }

    public async Task<int> GetDescendantCountAsync(Guid tenantId, CancellationToken ct = default)
    {
        var tenant = await GetByIdAsync(tenantId, ct);
        if (tenant == null)
            return 0;

        var pathPrefix = $"{tenant.HierarchyPath}{tenantId}/";
        return await AsNoTrackingIgnoreFilters()
            .Where(t => !t.IsDeleted && t.HierarchyPath.StartsWith(pathPrefix))
            .CountAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetDescendantIdsAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var tenant = await GetByIdAsync(tenantId, ct);
        if (tenant == null)
            return [];

        var pathPrefix = $"{tenant.HierarchyPath}{tenantId}/";
        return await AsNoTrackingIgnoreFilters()
            .Where(t => !t.IsDeleted && t.HierarchyPath.StartsWith(pathPrefix))
            .OrderByDescending(t => t.HierarchyLevel) // Bottom-up for proper cascade order
            .Select(t => t.Id)
            .ToListAsync(ct);
    }

    public async Task<int> CountChildrenAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(new TenantByParentSpec(tenantId))
            .CountAsync(ct);
    }

    public async Task<int> CountAvailablePermissionsAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        return await context
            .TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp => tp.TenantId == tenantId && !tp.IsDeleted)
            .CountAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetDirectChildIdsAsync(
        IEnumerable<Guid> parentIds,
        CancellationToken ct = default
    )
    {
        var parentIdList = parentIds.ToList();
        if (parentIdList.Count == 0)
            return [];

        return await AsNoTracking()
            .Where(t =>
                !t.IsDeleted
                && t.ParentTenantId != null
                && parentIdList.Contains(t.ParentTenantId.Value)
            )
            .Select(t => t.Id)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Lightweight count — NO Include(), NO entity loading, just SELECT COUNT(*).
    /// </summary>
    public async Task<int> CountAsync(
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters(); // NO Include()!

        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return 0;
            query = query.Where(new TenantAccessibleSpec(accessibleTenantIds));
        }

        return await query.CountAsync(ct);
    }

    /// <inheritdoc />
    public async Task LockTenantForQuotaAsync(Guid tenantId, CancellationToken ct = default)
    {
        // Acquire a row-level lock by loading the entity with tracking.
        // Inside a transaction, this causes the database to hold a lock on the row
        // until the transaction commits (Oracle: row-level lock, PG: FOR UPDATE implicit,
        // SQL Server: shared lock upgraded to exclusive on write).
        var providerName = Context.Database.ProviderName ?? "";

        // Dynamically resolve table/column names from EF model metadata
        // so we never hardcode schema, table, or column names.
        var entityType = Context.Model.FindEntityType(typeof(Tenant))!;
        var schema = entityType.GetSchema();
        var tableName = entityType.GetTableName()!;
        var idColumn = entityType
            .FindProperty(nameof(Tenant.Id))!
            .GetColumnName(StoreObjectIdentifier.Table(tableName, schema));

        if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
        {
            // Oracle: SELECT ... FOR UPDATE acquires an exclusive row lock
            var qualifiedTable = string.IsNullOrEmpty(schema)
                ? $"\"{tableName}\""
                : $"\"{schema}\".\"{tableName}\"";
            var sql =
                $"SELECT \"{idColumn}\" FROM {qualifiedTable} WHERE \"{idColumn}\" = :p0 FOR UPDATE";
            await Context.Database.ExecuteSqlRawAsync(sql, [tenantId], ct);
        }
        else if (
            providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
            || providerName.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase)
        )
        {
            // PostgreSQL: SELECT ... FOR UPDATE
            var qualifiedTable = string.IsNullOrEmpty(schema)
                ? $"\"{tableName}\""
                : $"\"{schema}\".\"{tableName}\"";
            var sql =
                $"SELECT \"{idColumn}\" FROM {qualifiedTable} WHERE \"{idColumn}\" = {{0}} FOR UPDATE";
            await Context.Database.ExecuteSqlRawAsync(sql, [tenantId], ct);
        }
        else
        {
            // SQL Server: Use UPDLOCK hint for row-level locking
            var qualifiedTable = string.IsNullOrEmpty(schema)
                ? $"[{tableName}]"
                : $"[{schema}].[{tableName}]";
            var sql =
                $"SELECT [{idColumn}] FROM {qualifiedTable} WITH (UPDLOCK, ROWLOCK) WHERE [{idColumn}] = {{0}}";
            await Context.Database.ExecuteSqlRawAsync(sql, [tenantId], ct);
        }
    }
}
