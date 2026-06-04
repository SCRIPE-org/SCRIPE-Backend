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
    /// Get whether the admin is the system protected admin (the ONE god-mode admin).
    /// True only when admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null.
    /// </summary>
    Task<bool> GetIsSystemProtectedAdminAsync(Guid adminId, CancellationToken ct = default);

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
