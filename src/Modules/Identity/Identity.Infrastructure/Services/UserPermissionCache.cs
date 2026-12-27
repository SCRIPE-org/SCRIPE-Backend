using System.Collections.Concurrent;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;

namespace Identity.Infrastructure.Services;

/// <summary>
/// In-memory cache for user permissions.
/// Replaces storing permissions/roles/restricted_fields/permission_scopes in JWT claims.
///
/// Cache lifecycle:
/// - PRIMED on login, token refresh, impersonation (via <see cref="PrimeCache"/>)
/// - INVALIDATED on role/permission changes (via <see cref="InvalidateUser"/> / <see cref="InvalidateByRole"/>)
/// - AUTO-EXPIRES after 10 minutes (sliding) / 30 minutes (absolute)
/// - CACHE MISS loads from DB via <see cref="IUserRepository"/> and <see cref="IUserSecurityService"/>
/// </summary>
public sealed partial class UserPermissionCache : IUserPermissionCache
{
    private readonly IMemoryCache _cache;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<UserPermissionCache> _logger;
    private readonly IAuditHubSubscriptionRegistry? _auditHubSubscriptions;
    private readonly IDistributedCache? _distributedCache;

    private CancellationTokenSource _globalEvictionSource = new();
    private readonly object _evictionLock = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _loadLocks = new();
    private readonly ConcurrentDictionary<Guid, long> _lastEpochCheckTicks = new();
    private string _localGlobalEpoch = string.Empty;

    private const string PlatformOnlyCodesKey = "catalog:platform_only_permission_codes";
    private const string DefaultTenantKey = "catalog:default_active_tenant_id";

    private static string PermissionsKey(Guid userId) => $"user:{userId}:permissions";

    private static string RolesKey(Guid userId) => $"user:{userId}:roles";

    private static string RestrictedFieldsKey(Guid userId) => $"user:{userId}:restricted_fields";

    private static string PermissionScopesKey(Guid userId) => $"user:{userId}:permission_scopes";

    private static string PermissionRecordScopesKey(Guid userId) =>
        $"user:{userId}:permission_record_scopes";

    private static string BoundGrantsKey(Guid userId) => $"user:{userId}:bound_grants";

    private static string LocalUserEpochKey(Guid userId) => $"user:{userId}:epoch";

    private const string DistributedGlobalEpochKey = "identity:perm:epoch:global";

    private static string DistributedUserEpochKey(Guid userId) =>
        $"identity:perm:epoch:user:{userId}";

    private static string IsSystemProtectedKey(Guid userId) =>
        $"user:{userId}:is_system_protected";

    /// <summary>
    /// Initializes a new instance of the <see cref="UserPermissionCache"/> class.
    /// </summary>
    /// <param name="cache">In-memory cache store.</param>
    /// <param name="serviceProvider">Root service provider used to open scopes on cache misses.</param>
    /// <param name="logger">Structured diagnostic logger.</param>
    /// <param name="auditHubSubscriptions">Optional SignalR subscription revocation registry.</param>
    /// <param name="distributedCache">Optional distributed cache used to propagate invalidation epochs across API instances.</param>
    public UserPermissionCache(
        IMemoryCache cache,
        IServiceProvider serviceProvider,
        ILogger<UserPermissionCache> logger,
        IAuditHubSubscriptionRegistry? auditHubSubscriptions = null,
        IDistributedCache? distributedCache = null
    )
    {
        _cache = cache;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _auditHubSubscriptions = auditHubSubscriptions;
        _distributedCache = distributedCache;
    }

    /// <inheritdoc />
    public async Task<HashSet<string>> GetPermissionsAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        await EnsureDistributedEpochFreshAsync(userId, ct);

        if (
            _cache.TryGetValue(PermissionsKey(userId), out HashSet<string>? cached)
            && cached != null
        )
            return cached;

        await LoadAndCacheAsync(userId, ct);

        return
            _cache.TryGetValue(PermissionsKey(userId), out HashSet<string>? loaded)
            && loaded != null
            ? loaded
            : [];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetRolesAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        await EnsureDistributedEpochFreshAsync(userId, ct);

        if (
            _cache.TryGetValue(RolesKey(userId), out IReadOnlyList<string>? cached)
            && cached != null
        )
            return cached;

        await LoadAndCacheAsync(userId, ct);

        return
            _cache.TryGetValue(RolesKey(userId), out IReadOnlyList<string>? loaded)
            && loaded != null
            ? loaded
            : [];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, List<string>>> GetRestrictedFieldsAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        await EnsureDistributedEpochFreshAsync(userId, ct);

        ct.ThrowIfCancellationRequested();
        if (CachedRestrictedFields(userId) is { } cached)
            return cached;

        await LoadAndCacheAsync(userId, ct, requireRestrictedFields: true);

        // An empty map is an authoritative policy. Missing data after a refill is not.
        return CachedRestrictedFields(userId)
            ?? throw new ServiceUnavailableException("Field restriction policy is unavailable.");
    }

    private IReadOnlyDictionary<string, List<string>>? CachedRestrictedFields(Guid userId)
    {
        _cache.TryGetValue(
            RestrictedFieldsKey(userId),
            out IReadOnlyDictionary<string, List<string>>? fields
        );
        return fields;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> GetPermissionScopesAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        await EnsureDistributedEpochFreshAsync(userId, ct);

        if (
            _cache.TryGetValue(
                PermissionScopesKey(userId),
                out IReadOnlyDictionary<string, string>? cached
            )
            && cached != null
        )
        {
            return cached;
        }

        await LoadAndCacheAsync(userId, ct);

        return
            _cache.TryGetValue(
                PermissionScopesKey(userId),
                out IReadOnlyDictionary<string, string>? loaded
            )
            && loaded != null
            ? loaded
            : new Dictionary<string, string>();
    }

    /// <inheritdoc />
    public async Task<bool> GetIsSystemProtectedUserAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        await EnsureDistributedEpochFreshAsync(userId, ct);

        if (_cache.TryGetValue(IsSystemProtectedKey(userId), out bool cached))
            return cached;

        await LoadAndCacheAsync(userId, ct);

        return _cache.TryGetValue(IsSystemProtectedKey(userId), out bool loaded) && loaded;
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
}
