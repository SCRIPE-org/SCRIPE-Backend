// FILE-EXCEPTION: file length
using Core.Application.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Identity.Infrastructure.Services;

/// <summary>
/// In-memory cache for admin permissions.
/// Replaces storing permissions/roles/restricted_fields/permission_scopes in JWT claims.
///
/// Cache lifecycle:
/// - PRIMED on login, token refresh, impersonation (via PrimeCache)
/// - INVALIDATED on role/permission changes (via InvalidateAdmin/InvalidateByRole)
/// - AUTO-EXPIRES after 10 minutes (configurable via SlidingExpiration)
/// - CACHE MISS loads from DB via IAdminRepository + IAdminSecurityService
/// </summary>
public sealed class AdminPermissionCache : IAdminPermissionCache
{
    private readonly IMemoryCache _cache;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AdminPermissionCache> _logger;
    private readonly IAuditHubSubscriptionRegistry? _auditHubSubscriptions;

    // Global eviction token — cancelling this evicts ALL cache entries
    private CancellationTokenSource _globalEvictionSource = new();
    private readonly object _evictionLock = new();

    // Cache keys
    private static string PermissionsKey(Guid adminId) => $"admin:{adminId}:permissions";

    private static string RolesKey(Guid adminId) => $"admin:{adminId}:roles";

    private static string RestrictedFieldsKey(Guid adminId) => $"admin:{adminId}:restricted_fields";

    private static string PermissionScopesKey(Guid adminId) => $"admin:{adminId}:permission_scopes";

    private static string IsSystemProtectedKey(Guid adminId) =>
        $"admin:{adminId}:is_system_protected";

    // Process-wide (not per-admin) — the catalog's PlatformOnly flag set
    private const string PlatformOnlyCodesKey = "catalog:platform_only_permission_codes";

    private MemoryCacheEntryOptions CreateCacheOptions()
    {
        var options = new MemoryCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromMinutes(10),
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30),
        };

        // Attach the global eviction token so InvalidateAll() can evict all entries
        lock (_evictionLock)
        {
            options.AddExpirationToken(new CancellationChangeToken(_globalEvictionSource.Token));
        }

        return options;
    }

    public AdminPermissionCache(
        IMemoryCache cache,
        IServiceProvider serviceProvider,
        ILogger<AdminPermissionCache> logger,
        IAuditHubSubscriptionRegistry? auditHubSubscriptions = null
    )
    {
        _cache = cache;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _auditHubSubscriptions = auditHubSubscriptions;
    }

    public async Task<HashSet<string>> GetPermissionsAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        if (
            _cache.TryGetValue(PermissionsKey(adminId), out HashSet<string>? cached)
            && cached != null
        )
            return cached;

        // Cache miss — load from DB
        await LoadAndCacheAsync(adminId, ct);

        return
            _cache.TryGetValue(PermissionsKey(adminId), out HashSet<string>? loaded)
            && loaded != null
            ? loaded
            : [];
    }

    public async Task<IReadOnlyList<string>> GetRolesAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        if (
            _cache.TryGetValue(RolesKey(adminId), out IReadOnlyList<string>? cached)
            && cached != null
        )
            return cached;

        await LoadAndCacheAsync(adminId, ct);

        return
            _cache.TryGetValue(RolesKey(adminId), out IReadOnlyList<string>? loaded)
            && loaded != null
            ? loaded
            : [];
    }

    public async Task<IReadOnlyDictionary<string, List<string>>> GetRestrictedFieldsAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        if (
            _cache.TryGetValue(
                RestrictedFieldsKey(adminId),
                out IReadOnlyDictionary<string, List<string>>? cached
            )
            && cached != null
        )
            return cached;

        await LoadAndCacheAsync(adminId, ct);

        return
            _cache.TryGetValue(
                RestrictedFieldsKey(adminId),
                out IReadOnlyDictionary<string, List<string>>? loaded
            )
            && loaded != null
            ? loaded
            : new Dictionary<string, List<string>>();
    }

    public async Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        if (
            _cache.TryGetValue(
                PermissionScopesKey(adminId),
                out IReadOnlyDictionary<string, string>? cached
            )
            && cached != null
        )
            return cached;

        await LoadAndCacheAsync(adminId, ct);

        return
            _cache.TryGetValue(
                PermissionScopesKey(adminId),
                out IReadOnlyDictionary<string, string>? loaded
            )
            && loaded != null
            ? loaded
            : new Dictionary<string, string>();
    }

    public async Task<bool> GetIsSystemProtectedAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        if (_cache.TryGetValue(IsSystemProtectedKey(adminId), out bool cached))
            return cached;

        // Cache miss — load from DB
        await LoadAndCacheAsync(adminId, ct);

        return _cache.TryGetValue(IsSystemProtectedKey(adminId), out bool loaded) && loaded;
    }

    public async Task<HashSet<string>> GetPlatformOnlyPermissionCodesAsync(
        CancellationToken ct = default
    )
    {
        if (_cache.TryGetValue(PlatformOnlyCodesKey, out HashSet<string>? cached) && cached != null)
            return cached;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var permissionRepository =
                scope.ServiceProvider.GetRequiredService<IPermissionRepository>();
            var codes = await permissionRepository.GetPlatformOnlyCodesAsync(ct);

            var result = new HashSet<string>(codes, StringComparer.OrdinalIgnoreCase);
            _cache.Set(PlatformOnlyCodesKey, result, CreateCacheOptions());
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load PlatformOnly permission codes from DB");
            // Fail closed is not possible here without knowing the caller's intent;
            // an empty set simply means the defense-in-depth check is skipped this
            // request — the primary grant-time PlatformOnly filter is unaffected.
            return [];
        }
    }

    public async Task<Guid?> GetDefaultTenantIdAsync(CancellationToken ct = default)
    {
        const string defaultTenantKey = "catalog:default_active_tenant_id";
        if (_cache.TryGetValue(defaultTenantKey, out Guid? cached) && cached.HasValue)
        {
            return cached;
        }

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var tenantRepo = scope.ServiceProvider.GetService<ITenantRepository>();
            if (tenantRepo != null)
            {
                var (tenants, total) = await tenantRepo.GetPagedAsync(
                    page: 1,
                    pageSize: 1,
                    parentTenantId: null,
                    search: null,
                    accessibleTenantIds: null,
                    ct: ct
                );
                if (total > 0 && tenants.Count > 0)
                {
                    var id = tenants[0].Id;
                    _cache.Set(defaultTenantKey, (Guid?)id, TimeSpan.FromMinutes(30));
                    return id;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to resolve default tenant ID for superadmin fallback");
        }

        return null;
    }

    public bool TryGetCachedPermissions(Guid adminId, out HashSet<string>? permissions)
    {
        return _cache.TryGetValue(PermissionsKey(adminId), out permissions) && permissions != null;
    }

    public bool TryGetCachedRoles(Guid adminId, out IReadOnlyList<string>? roles)
    {
        return _cache.TryGetValue(RolesKey(adminId), out roles) && roles != null;
    }

    public bool TryGetCachedIsSystemProtectedAdmin(Guid adminId, out bool isSystemProtected)
    {
        if (_cache.TryGetValue(IsSystemProtectedKey(adminId), out bool? val) && val.HasValue)
        {
            isSystemProtected = val.Value;
            return true;
        }
        isSystemProtected = false;
        return false;
    }

    public bool TryGetCachedDefaultTenantId(out Guid? tenantId)
    {
        const string defaultTenantKey = "catalog:default_active_tenant_id";
        return _cache.TryGetValue(defaultTenantKey, out tenantId);
    }

    public void PrimeCache(
        Guid adminId,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions,
        IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
        IReadOnlyDictionary<string, string>? permissionScopes = null,
        bool isSystemProtectedAdmin = false
    )
    {
        var cacheOptions = CreateCacheOptions();

        _cache.Set(
            PermissionsKey(adminId),
            new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase),
            cacheOptions
        );
        _cache.Set(RolesKey(adminId), roles, cacheOptions);
        _cache.Set(
            RestrictedFieldsKey(adminId),
            restrictedFields
                ?? (IReadOnlyDictionary<string, List<string>>)
                    new Dictionary<string, List<string>>(),
            cacheOptions
        );
        _cache.Set(
            PermissionScopesKey(adminId),
            permissionScopes
                ?? (IReadOnlyDictionary<string, string>)new Dictionary<string, string>(),
            cacheOptions
        );
        _cache.Set(IsSystemProtectedKey(adminId), isSystemProtectedAdmin, cacheOptions);

        _logger.LogDebug(
            "Primed permission cache for admin {AdminId} with {Count} permissions (SystemProtected={IsProtected})",
            adminId,
            permissions.Count,
            isSystemProtectedAdmin
        );
    }

    public void InvalidateAdmin(Guid adminId)
    {
        _cache.Remove(PermissionsKey(adminId));
        _cache.Remove(RolesKey(adminId));
        _cache.Remove(RestrictedFieldsKey(adminId));
        _cache.Remove(PermissionScopesKey(adminId));
        _cache.Remove(IsSystemProtectedKey(adminId));
        _auditHubSubscriptions?.RequestAdminRevocation(adminId);

        _logger.LogDebug("Invalidated permission cache for admin {AdminId}", adminId);
    }

    public void InvalidateByRole(Guid roleId)
    {
        // When a role's permissions change, we can't know which admins have this role
        // without a DB query. So we invalidate ALL cached entries.
        // This is safe because cache misses auto-reload from DB.
        // This operation is rare (only when an admin edits role permissions).
        InvalidateAll();
        _logger.LogDebug("Invalidated all permission caches due to role {RoleId} change", roleId);
    }

    public void InvalidateAll()
    {
        lock (_evictionLock)
        {
            // Cancel the old token — this evicts ALL entries that were created with it
            _globalEvictionSource.Cancel();
            _globalEvictionSource.Dispose();
            // Create a fresh token for new entries going forward
            _globalEvictionSource = new CancellationTokenSource();
        }

        _auditHubSubscriptions?.RequestAllRevocation();
        _logger.LogInformation("Invalidated ALL admin permission cache entries");
    }

    /// <summary>
    /// Cache miss handler — loads admin data from DB and caches it.
    /// Uses IServiceProvider to resolve scoped services within a new scope.
    /// </summary>
    private async Task LoadAndCacheAsync(Guid adminId, CancellationToken ct)
    {
        try
        {
            // Create a scope since this service is singleton but repositories are scoped
            using var scope = _serviceProvider.CreateScope();
            var adminRepository = scope.ServiceProvider.GetRequiredService<IAdminRepository>();
            var securityService = scope.ServiceProvider.GetRequiredService<IAdminSecurityService>();

            var admin = await adminRepository.GetWithRolesAsync(adminId, ct);
            if (admin == null)
            {
                _logger.LogWarning(
                    "Cache miss for admin {AdminId} — admin not found in DB",
                    adminId
                );
                // Cache empty sets to prevent repeated DB lookups for non-existent admins
                PrimeCache(adminId, [], []);
                return;
            }

            // Guard: do not grant permissions to deactivated or soft-deleted admins
            if (!admin.IsActive || admin.IsDeleted)
            {
                _logger.LogWarning(
                    "Cache miss for admin {AdminId} — admin is {Status}, caching empty permissions",
                    adminId,
                    admin.IsDeleted ? "deleted" : "deactivated"
                );
                PrimeCache(adminId, [], []);
                return;
            }

            var tokenData = securityService.ExtractTokenData(admin);
            PrimeCache(
                adminId,
                tokenData.Roles,
                tokenData.Permissions,
                tokenData.RestrictedFields,
                tokenData.PermissionScopes,
                tokenData.IsSystemProtectedAdmin
            );

            _logger.LogDebug(
                "Cache miss resolved for admin {AdminId} — loaded {Count} permissions from DB",
                adminId,
                tokenData.Permissions.Count
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load permissions from DB for admin {AdminId}", adminId);
            // Don't cache on error — let it retry next request
        }
    }
}
