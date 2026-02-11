using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository interface for TenantMenuOverride entity.
/// </summary>
public interface ITenantMenuOverrideRepository : IRepository<TenantMenuOverride, Guid>
{
    /// <summary>
    /// Get all overrides for a specific menu item across all scopes.
    /// </summary>
    Task<IReadOnlyList<TenantMenuOverride>> GetByMenuItemIdAsync(
        Guid menuItemId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get overrides for a specific admin (User scope).
    /// </summary>
    Task<IReadOnlyList<TenantMenuOverride>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get overrides visible to a specific tenant (Tenant + TenantAndChildren scopes).
    /// Includes overrides from parent tenants with TenantAndChildren scope.
    /// </summary>
    Task<IReadOnlyList<TenantMenuOverride>> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get overrides from ancestor tenants with TenantAndChildren scope.
    /// Used during override resolution to walk the parent chain.
    /// </summary>
    Task<IReadOnlyList<TenantMenuOverride>> GetAncestorOverridesAsync(
        IEnumerable<Guid> ancestorTenantIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Find a specific override by its unique key (MenuItemId + TenantId + AdminId).
    /// Used for upsert operations.
    /// </summary>
    Task<TenantMenuOverride?> FindByKeyAsync(
        Guid menuItemId,
        Guid? tenantId,
        Guid? adminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get ALL overrides relevant for resolving a specific admin's menu.
    /// Combines: User overrides (AdminId match) + Tenant overrides + Ancestor TenantAndChildren.
    /// </summary>
    Task<IReadOnlyList<TenantMenuOverride>> GetResolvedOverridesAsync(
        Guid? adminId,
        Guid? tenantId,
        IEnumerable<Guid> ancestorTenantIds,
        CancellationToken ct = default
    );
}
