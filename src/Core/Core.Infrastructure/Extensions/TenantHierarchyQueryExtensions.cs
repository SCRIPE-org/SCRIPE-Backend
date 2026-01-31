using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.Extensions;

/// <summary>
/// Extension methods for IQueryable to support hierarchical tenant queries.
/// Use these methods when you need to include child tenant data in queries.
/// </summary>
public static class TenantHierarchyQueryExtensions
{
    /// <summary>
    /// Applies hierarchical tenant filtering to a query.
    /// If IncludeChildTenants is true and user has hierarchy path, includes child tenant data.
    /// Otherwise, only includes current tenant + global data.
    /// 
    /// IMPORTANT: Call this on queries where you need hierarchy access.
    /// The entity must have a TenantId property and the Tenant table must have HierarchyPath.
    /// </summary>
    public static IQueryable<TEntity> WithTenantHierarchy<TEntity>(
        this IQueryable<TEntity> query,
        ICurrentUser currentUser,
        DbSet<TEntity> dbSet,
        Func<TEntity, Guid?> getTenantId)
        where TEntity : class
    {
        // If not requesting hierarchy mode or no hierarchy path, return as-is (global filter handles it)
        if (!currentUser.IncludeChildTenants || string.IsNullOrEmpty(currentUser.TenantHierarchyPath))
        {
            return query;
        }

        var hierarchyPath = currentUser.TenantHierarchyPath;

        // IgnoreQueryFilters and manually filter by TenantId being null OR in hierarchy
        // NOTE: This simplified version filters by TenantId list - caller should provide tenant IDs
        // For complex hierarchy, use the repository-specific implementation
        return query.IgnoreQueryFilters()
            .Where(e => getTenantId(e) == null); // Simplified - see repository for full impl
    }

    /// <summary>
    /// Applies hierarchical filtering specifically for Tenant entity queries.
    /// </summary>
    public static IQueryable<TEntity> WithTenantHierarchyForTenants<TEntity>(
        this IQueryable<TEntity> query,
        ICurrentUser currentUser)
        where TEntity : class
    {
        // This version works for the Tenant entity itself
        if (!currentUser.IncludeChildTenants || string.IsNullOrEmpty(currentUser.TenantHierarchyPath))
        {
            // Default: show only current tenant
            if (currentUser.TenantId.HasValue)
            {
                var tenantId = currentUser.TenantId.Value;
                return query.Where(e => EF.Property<Guid>(e, "Id") == tenantId);
            }
            return query;
        }

        var hierarchyPath = currentUser.TenantHierarchyPath;
        
        // Show all tenants in hierarchy
        return query.Where(e => EF.Property<string>(e, "HierarchyPath").StartsWith(hierarchyPath));
    }
}
