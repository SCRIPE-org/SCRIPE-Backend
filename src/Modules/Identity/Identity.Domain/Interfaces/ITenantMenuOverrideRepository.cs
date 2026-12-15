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

    /// <summary>
    /// Locates an active legacy pre-hardening personal override (<c>Scope = User</c>,
    /// <c>TenantId = null</c>) owned by <paramref name="adminId"/> across tenant query filters so
    /// the owner can explicitly retire or delete it from inside a tenant session.
    /// </summary>
    Task<TenantMenuOverride?> FindLegacyUnscopedUserOverrideByIdAsync(
        Guid id,
        Guid adminId,
        CancellationToken ct = default
    ) => Task.FromResult<TenantMenuOverride?>(null);

    /// <summary>
    /// Locates an active legacy pre-hardening personal override (<c>Scope = User</c>,
    /// <c>TenantId = null</c>) by <paramref name="menuItemId"/> and owner <paramref name="adminId"/>
    /// so in-tenant saves atomically retire it.
    /// </summary>
    Task<TenantMenuOverride?> FindLegacyUnscopedUserOverrideByKeyAsync(
        Guid menuItemId,
        Guid adminId,
        CancellationToken ct = default
    ) => Task.FromResult<TenantMenuOverride?>(null);

    /// <summary>
    /// Gets all active user-scoped menu overrides within a tenant across all administrators.
    /// </summary>
    Task<IReadOnlyList<TenantMenuOverride>> GetActiveUserOverridesForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<TenantMenuOverride>>([]);
}
