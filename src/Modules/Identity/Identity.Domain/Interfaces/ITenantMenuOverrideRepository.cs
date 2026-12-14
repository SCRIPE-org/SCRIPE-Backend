using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling tenant menu override repository actions.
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

    /// <summary>Gets user-scoped overrides for a specific admin within an explicit tenant context.</summary>
    Task<IReadOnlyList<TenantMenuOverride>> GetByAdminIdAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get overrides for a specific tenant (Tenant scope only).
    /// </summary>
    Task<IReadOnlyList<TenantMenuOverride>> GetByTenantIdAsync(
        Guid tenantId,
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
    /// Combines: User overrides (AdminId match) + Tenant overrides (TenantId match).
    /// Simple 2-level resolution — no ancestor walking.
    /// </summary>
    Task<IReadOnlyList<TenantMenuOverride>> GetResolvedOverridesAsync(
        Guid? adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );
}
