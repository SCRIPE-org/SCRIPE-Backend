using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Tenant hierarchy traversal, permission counting, and quota row-locking for <see cref="TenantRepository"/>.
/// </summary>
public partial class TenantRepository
{
    /// <summary>
    /// Retrieves all non-deleted descendant tenants whose hierarchy path begins with the supplied prefix.
    /// </summary>
    public async Task<IReadOnlyList<Tenant>> GetDescendantsAsync(
        string hierarchyPath,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(t =>
                !t.IsDeleted
                && t.HierarchyPath.StartsWith(hierarchyPath)
                && t.HierarchyPath != hierarchyPath
            )
            .ToListAsync(ct);
    }

    /// <summary>
    /// Counts active descendant tenants beneath the specified parent tenant.
    /// </summary>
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

    /// <summary>
    /// Retrieves descendant tenant identifiers ordered bottom-up for cascade operations.
    /// </summary>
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
            .OrderByDescending(t => t.HierarchyLevel)
            .Select(t => t.Id)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Counts direct child tenants of the specified parent.
    /// </summary>
    public async Task<int> CountChildrenAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(new TenantByParentSpec(tenantId))
            .CountAsync(ct);
    }

    /// <summary>
    /// Counts permissions assigned to a tenant bypassing ambient tenant query filters.
    /// </summary>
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

    /// <summary>
    /// Retrieves identifiers of all direct active child tenants for the specified parent IDs.
    /// </summary>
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
    /// Counts tenants within the accessible scope without loading entities or related data.
    /// </summary>
    public async Task<int> CountAsync(
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters().Where(t => !t.IsDeleted);

        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return 0;
            query = query.Where(new TenantAccessibleSpec(accessibleTenantIds));
        }

        return await query.CountAsync(ct);
    }

    /// <summary>
    /// Counts customer tenants (<see cref="TenantKind.Customer"/>) within the accessible scope without loading entities.
    /// </summary>
    public async Task<int> CountCustomerTenantsAsync(
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        bool activeOnly = false,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters()
            .Where(t => !t.IsDeleted && t.Kind == TenantKind.Customer);

        if (activeOnly)
            query = query.Where(t => t.IsActive && !t.IsSuspended);

        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
                return 0;
            query = query.Where(new TenantAccessibleSpec(accessibleTenantIds));
        }

        return await query.CountAsync(ct);
    }

    /// <summary>
    /// Checks whether the specified tenant exists, is not deleted, is active, and is not suspended.
    /// </summary>
    public async Task<bool> IsActiveTenantAsync(Guid id, CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .AnyAsync(t => t.Id == id && !t.IsDeleted && t.IsActive && !t.IsSuspended, ct);
    }

    /// <summary>
    /// Retrieves a paginated list of active, non-deleted, non-suspended tenants authorized for switching.
    /// </summary>
    public async Task<(IReadOnlyList<Tenant> Items, int TotalCount)> GetSwitchablePagedAsync(
        int page,
        int pageSize,
        string? search = null,
        IReadOnlyList<Guid>? accessibleTenantIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTrackingIgnoreFilters()
            .Where(t => !t.IsDeleted && t.IsActive && !t.IsSuspended);

        if (accessibleTenantIds != null)
        {
            if (accessibleTenantIds.Count == 0)
            {
                return (Array.Empty<Tenant>(), 0);
            }

            query = query.Where(new TenantAccessibleSpec(accessibleTenantIds));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(new TenantSearchSpec(search));
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(t => t.HierarchyLevel)
            .ThenBy(t => t.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <summary>
    /// Acquires a provider-specific row-level database lock on the tenant row for quota serialization.
    /// </summary>
    public async Task LockTenantForQuotaAsync(Guid tenantId, CancellationToken ct = default)
    {
        var providerName = Context.Database.ProviderName ?? "";
        if (
            !Context.Database.IsRelational()
            || providerName.Contains("InMemory", StringComparison.OrdinalIgnoreCase)
        )
        {
            return;
        }

        var entityType = Context.Model.FindEntityType(typeof(Tenant))!;
        var schema = entityType.GetSchema();
        var tableName = entityType.GetTableName()!;
        var idColumn = entityType
            .FindProperty(nameof(Tenant.Id))!
            .GetColumnName(StoreObjectIdentifier.Table(tableName, schema));

        if (providerName.Contains("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            var sql = $"SELECT \"{idColumn}\" FROM \"{tableName}\" WHERE \"{idColumn}\" = {{0}}";
            await Context.Database.ExecuteSqlRawAsync(sql, [tenantId], ct);
        }
        else if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
        {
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
            var qualifiedTable = string.IsNullOrEmpty(schema)
                ? $"\"{tableName}\""
                : $"\"{schema}\".\"{tableName}\"";
            var sql =
                $"SELECT \"{idColumn}\" FROM {qualifiedTable} WHERE \"{idColumn}\" = {{0}} FOR UPDATE";
            await Context.Database.ExecuteSqlRawAsync(sql, [tenantId], ct);
        }
        else
        {
            var qualifiedTable = string.IsNullOrEmpty(schema)
                ? $"[{tableName}]"
                : $"[{schema}].[{tableName}]";
            var sql =
                $"SELECT [{idColumn}] FROM {qualifiedTable} WITH (UPDLOCK, ROWLOCK) WHERE [{idColumn}] = {{0}}";
            await Context.Database.ExecuteSqlRawAsync(sql, [tenantId], ct);
        }
    }

    /// <summary>
    /// Retrieves identifiers of all non-deleted internal platform tenants.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetInternalTenantIdsAsync(CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(t => !t.IsDeleted && t.Kind == TenantKind.Internal)
            .Select(t => t.Id)
            .ToListAsync(ct);
    }
}
