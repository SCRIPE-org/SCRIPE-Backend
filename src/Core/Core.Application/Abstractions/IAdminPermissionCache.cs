using Core.Application.Authorization;

namespace Core.Application.Abstractions;

/// <summary>
/// Server-side cache for admin permissions, roles, restricted fields, and permission scopes.
/// Replaces storing these in JWT claims — keeps the token lean (~400 bytes).
/// </summary>
public interface IAdminPermissionCache
{
    /// <summary>
    /// Get cached permissions for an admin. Returns empty set if not cached (triggers DB load).
    /// </summary>
    Task<HashSet<string>> GetPermissionsAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Get cached roles for an admin.
    /// </summary>
    Task<IReadOnlyList<string>> GetRolesAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Get cached restricted fields for field-level security (FLS).
    /// </summary>
    Task<IReadOnlyDictionary<string, List<string>>> GetRestrictedFieldsAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get cached permission scope overrides.
    /// </summary>
    Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get cached intra-tenant per-action record scopes (Option D Axis 2).
    /// </summary>
    Task<IReadOnlyDictionary<string, string>> GetPermissionRecordScopesAsync(
        Guid adminId,
        CancellationToken ct = default
    ) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        );

    /// <summary>
    /// Get cached indivisible 8-tuple <see cref="BoundGrant"/> set for this admin.
    /// </summary>
    Task<IReadOnlyList<BoundGrant>> GetBoundGrantsAsync(
        Guid adminId,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<BoundGrant>>(Array.Empty<BoundGrant>());

    /// <summary>
    /// Get whether the admin is the system protected admin (the ONE god-mode admin).
    /// True only when admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null.
    /// </summary>
    Task<bool> GetIsSystemProtectedAdminAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>
    /// Get the set of permission codes ("resource.action") flagged PlatformOnly in the catalog.
    /// Process-wide, not per-admin. Used as a defense-in-depth check at authorization time:
    /// even if a tenant-scoped admin's cached permission set somehow contains one of these
    /// (stale pre-fix grant, direct DB edit, a future regression in the grant path), the
    /// authorization handler still denies it unless the caller is platform-scoped.
    /// </summary>
    Task<HashSet<string>> GetPlatformOnlyPermissionCodesAsync(CancellationToken ct = default);

    /// <summary>
    /// Get the default active tenant ID for fallback operations when superadmin has no explicit tenant context.
    /// </summary>
    Task<Guid?> GetDefaultTenantIdAsync(CancellationToken ct = default);

    /// <summary>
    /// Try get cached permissions synchronously without blocking or querying DB.
    /// </summary>
    bool TryGetCachedPermissions(Guid adminId, out HashSet<string>? permissions)
    {
        permissions = null;
        return false;
    }

    /// <summary>
    /// Try get cached roles synchronously without blocking or querying DB.
    /// </summary>
    bool TryGetCachedRoles(Guid adminId, out IReadOnlyList<string>? roles)
    {
        roles = null;
        return false;
    }

    /// <summary>
    /// Try get cached IsSystemProtectedAdmin status synchronously.
    /// </summary>
    bool TryGetCachedIsSystemProtectedAdmin(Guid adminId, out bool isSystemProtected)
    {
        isSystemProtected = false;
        return false;
    }

    /// <summary>
    /// Try get cached default active tenant ID synchronously.
    /// </summary>
    bool TryGetCachedDefaultTenantId(out Guid? tenantId)
    {
        tenantId = null;
        return false;
    }

    /// <summary>
    /// Prime the cache with pre-extracted token data (called on login, refresh, impersonate).
    /// </summary>
    void PrimeCache(
        Guid adminId,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions,
        IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
        IReadOnlyDictionary<string, string>? permissionScopes = null,
        bool isSystemProtectedAdmin = false
    );

    /// <summary>
    /// Prime cached per-action record scopes and indivisible <see cref="BoundGrant"/> tuples alongside
    /// the primary admin cache entry.
    /// </summary>
    void PrimeRecordScopesAndGrants(
        Guid adminId,
        IReadOnlyDictionary<string, string>? permissionRecordScopes,
        IReadOnlyList<BoundGrant>? boundGrants,
        DateTime? nearestDelegationBoundaryUtc = null
    ) { }

    /// <summary>
    /// Invalidate cache for a specific admin (called on role/permission changes).
    /// </summary>
    void InvalidateAdmin(Guid adminId);

    /// <summary>
    /// Invalidate cache for all admins that have a specific role (called on role permission changes).
    /// </summary>
    void InvalidateByRole(Guid roleId);

    /// <summary>
    /// Invalidate all cached admin permissions (nuclear option).
    /// </summary>
    void InvalidateAll();
}
