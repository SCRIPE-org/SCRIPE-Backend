namespace Core.Application.Abstractions;

/// <summary>
/// Manages per-user, per-tenant, and global navigation cache version stamps so personal
/// mutations (pins, startup preferences, user menu overrides) invalidate only the acting
/// admin's navigation cache without wiping caches globally across tenants and users.
/// </summary>
public interface INavigationCacheStampService
{
    /// <summary>
    /// Reads the composite navigation version stamp token (<c>g.t.u</c>) for the given principal and tenant.
    /// </summary>
    Task<string> GetStampTokenAsync(Guid? userId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>
    /// Advances the per-user navigation version stamp (<c>nav:v:u:{userId}</c>).
    /// </summary>
    Task BumpUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Advances the per-tenant navigation version stamp (<c>nav:v:t:{tenantId}</c>).
    /// </summary>
    Task BumpTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Advances the global navigation version stamp (<c>nav:v:g</c>) for platform-wide catalog/edition updates.
    /// </summary>
    Task BumpGlobalAsync(CancellationToken ct = default);
}
