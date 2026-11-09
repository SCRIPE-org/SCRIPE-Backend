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
    /// Pass the list of accessible tenant IDs from IDataScopeService.GetAccessibleTenantIdsAsync().
    /// </summary>
    public static IQueryable<TEntity> WithTenantHierarchy<TEntity>(
        this IQueryable<TEntity> query,
        ICurrentUser currentUser,
        IReadOnlyList<Guid>? accessibleTenantIds
    )
        where TEntity : class, ITenantAwareEntity
    {
        // If not requesting hierarchy mode or no accessible tenants, return as-is (global filter handles it)
        if (
            !currentUser.IncludeChildTenants
            || string.IsNullOrEmpty(currentUser.TenantHierarchyPath)
        )
        {
            return query;
        }

        // If null = super admin without drill-down, filter to platform-only data
        if (accessibleTenantIds == null)
        {
            return query.Where(e => e.TenantId == null);
        }

        // Filter by accessible tenant IDs (exclude null platform rows)
        return query
            .IgnoreQueryFilters()
            .Where(e => e.TenantId.HasValue && accessibleTenantIds.Contains(e.TenantId.Value));
    }

    /// <summary>
    /// Applies hierarchical filtering specifically for Tenant entity queries.
    /// </summary>
    public static IQueryable<TEntity> WithTenantHierarchyForTenants<TEntity>(
        this IQueryable<TEntity> query,
        ICurrentUser currentUser
    )
        where TEntity : class
    {
        // This version works for the Tenant entity itself
        if (
            !currentUser.IncludeChildTenants
            || string.IsNullOrEmpty(currentUser.TenantHierarchyPath)
        )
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
