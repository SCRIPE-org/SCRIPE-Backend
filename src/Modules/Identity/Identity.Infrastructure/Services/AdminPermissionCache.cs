using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Core.Application.Authorization;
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
/// - PRIMED on login, token refresh, impersonation (via <see cref="PrimeCache"/>)
/// - INVALIDATED on role/permission changes (via <see cref="InvalidateAdmin"/> / <see cref="InvalidateByRole"/>)
/// - AUTO-EXPIRES after 10 minutes (sliding) / 30 minutes (absolute)
/// - CACHE MISS loads from DB via <see cref="IAdminRepository"/> and <see cref="IAdminSecurityService"/>
/// </summary>
public sealed partial class AdminPermissionCache : IAdminPermissionCache
{
    private readonly IMemoryCache _cache;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AdminPermissionCache> _logger;
    private readonly IAuditHubSubscriptionRegistry? _auditHubSubscriptions;

    private CancellationTokenSource _globalEvictionSource = new();
    private readonly object _evictionLock = new();
    private static readonly ConcurrentDictionary<Guid, DateTime> PendingDelegationBoundaries =
        new();

    internal static void RecordDelegationBoundary(Guid adminId, DateTime? boundaryUtc)
    {
        if (boundaryUtc is DateTime b && b > DateTime.UtcNow)
        {
            PendingDelegationBoundaries.AddOrUpdate(adminId, b, (_, existing) =>
                b < existing ? b : existing
            );
        }
    }

    private const string PlatformOnlyCodesKey = "catalog:platform_only_permission_codes";
    private const string DefaultTenantKey = "catalog:default_active_tenant_id";

    private static string PermissionsKey(Guid adminId) => $"admin:{adminId}:permissions";

    private static string RolesKey(Guid adminId) => $"admin:{adminId}:roles";

    private static string RestrictedFieldsKey(Guid adminId) => $"admin:{adminId}:restricted_fields";

    private static string PermissionScopesKey(Guid adminId) => $"admin:{adminId}:permission_scopes";

    private static string PermissionRecordScopesKey(Guid adminId) =>
        $"admin:{adminId}:permission_record_scopes";

    private static string BoundGrantsKey(Guid adminId) => $"admin:{adminId}:bound_grants";

    private static string IsSystemProtectedKey(Guid adminId) =>
        $"admin:{adminId}:is_system_protected";

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminPermissionCache"/> class.
    /// </summary>
    /// <param name="cache">In-memory cache store.</param>
    /// <param name="serviceProvider">Root service provider used to open scopes on cache misses.</param>
    /// <param name="logger">Structured diagnostic logger.</param>
    /// <param name="auditHubSubscriptions">Optional SignalR subscription revocation registry.</param>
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

    /// <inheritdoc />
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

        await LoadAndCacheAsync(adminId, ct);

        return
            _cache.TryGetValue(PermissionsKey(adminId), out HashSet<string>? loaded)
            && loaded != null
            ? loaded
            : [];
    }

    /// <inheritdoc />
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

    /// <inheritdoc />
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
        {
            return cached;
        }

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

    /// <inheritdoc />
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
        {
            return cached;
        }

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

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> GetPermissionRecordScopesAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        if (
            _cache.TryGetValue(
                PermissionRecordScopesKey(adminId),
                out IReadOnlyDictionary<string, string>? cached
            )
            && cached != null
        )
        {
            return cached;
        }

        await LoadAndCacheAsync(adminId, ct);

        return
            _cache.TryGetValue(
                PermissionRecordScopesKey(adminId),
                out IReadOnlyDictionary<string, string>? loaded
            )
            && loaded != null
            ? loaded
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BoundGrant>> GetBoundGrantsAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        if (
            _cache.TryGetValue(
                BoundGrantsKey(adminId),
                out IReadOnlyList<BoundGrant>? cached
            )
            && cached != null
        )
        {
            return cached;
        }

        await LoadAndCacheAsync(adminId, ct);

        return
            _cache.TryGetValue(
                BoundGrantsKey(adminId),
                out IReadOnlyList<BoundGrant>? loaded
            )
            && loaded != null
            ? loaded
            : Array.Empty<BoundGrant>();
    }

    /// <inheritdoc />
    public async Task<bool> GetIsSystemProtectedAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        if (_cache.TryGetValue(IsSystemProtectedKey(adminId), out bool cached))
            return cached;

        await LoadAndCacheAsync(adminId, ct);

        return _cache.TryGetValue(IsSystemProtectedKey(adminId), out bool loaded) && loaded;
    }

    /// <inheritdoc />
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
            return [];
        }
    }

    /// <inheritdoc />
    public async Task<Guid?> GetDefaultTenantIdAsync(CancellationToken ct = default)
    {
        if (_cache.TryGetValue(DefaultTenantKey, out Guid? cached) && cached.HasValue)
            return cached;

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var tenantRepo = scope.ServiceProvider.GetService<ITenantRepository>();
            if (tenantRepo != null)
            {
                var id = await tenantRepo.GetDefaultCatalogTenantIdAsync(ct);
                if (id.HasValue)
                {
                    _cache.Set(DefaultTenantKey, (Guid?)id.Value, TimeSpan.FromMinutes(30));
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

    private MemoryCacheEntryOptions CreateCacheOptions(DateTime? absoluteBoundaryUtc = null)
    {
        var now = DateTime.UtcNow;
        var maxExpiry = now.AddMinutes(30);
        var options = new MemoryCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromMinutes(10),
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30),
        };

        if (absoluteBoundaryUtc is DateTime boundary && boundary > now && boundary < maxExpiry)
        {
            options.AbsoluteExpirationRelativeToNow = null;
            options.AbsoluteExpiration = boundary;
            var remaining = boundary - now;
            if (remaining < TimeSpan.FromMinutes(10))
            {
                options.SlidingExpiration = remaining;
            }
        }

        lock (_evictionLock)
        {
            options.AddExpirationToken(new CancellationChangeToken(_globalEvictionSource.Token));
        }

        return options;
    }
}
