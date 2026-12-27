using Core.Application.Authorization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Cache read probes, priming, invalidation, and background hydration for <see cref="UserPermissionCache"/>.
/// </summary>
public sealed partial class UserPermissionCache
{
    /// <inheritdoc />
    public bool TryGetCachedPermissions(Guid userId, out HashSet<string>? permissions) =>
        _cache.TryGetValue(PermissionsKey(userId), out permissions) && permissions != null;

    /// <inheritdoc />
    public bool TryGetCachedRoles(Guid userId, out IReadOnlyList<string>? roles) =>
        _cache.TryGetValue(RolesKey(userId), out roles) && roles != null;

    /// <inheritdoc />
    public bool TryGetCachedIsSystemProtectedUser(Guid userId, out bool isSystemProtected)
    {
        if (_cache.TryGetValue(IsSystemProtectedKey(userId), out bool? val) && val.HasValue)
        {
            isSystemProtected = val.Value;
            return true;
        }

        isSystemProtected = false;
        return false;
    }

    /// <inheritdoc />
    public bool TryGetCachedDefaultTenantId(out Guid? tenantId) =>
        _cache.TryGetValue(DefaultTenantKey, out tenantId);

    /// <inheritdoc />
    public void PrimeCache(
        Guid userId,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions,
        IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
        IReadOnlyDictionary<string, string>? permissionScopes = null,
        bool isSystemProtectedUser = false
    )
    {
        PendingDelegationBoundaries.TryRemove(userId, out var recordedBoundary);
        PrimeCacheWithBoundary(
            userId,
            roles,
            permissions,
            restrictedFields,
            permissionScopes,
            isSystemProtectedUser,
            recordedBoundary == default ? null : recordedBoundary
        );
    }

    /// <summary>
    /// Primes the permission cache for a user while clamping entry TTL to an upcoming
    /// delegation or break-glass boundary timestamp.
    /// </summary>
    public void PrimeCacheWithBoundary(
        Guid userId,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions,
        IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
        IReadOnlyDictionary<string, string>? permissionScopes = null,
        bool isSystemProtectedUser = false,
        DateTime? nearestDelegationBoundaryUtc = null
    )
    {
        var cacheOptions = CreateCacheOptions(nearestDelegationBoundaryUtc);

        _cache.Set(
            PermissionsKey(userId),
            new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase),
            cacheOptions
        );
        _cache.Set(RolesKey(userId), roles, cacheOptions);
        _cache.Set(
            RestrictedFieldsKey(userId),
            restrictedFields ?? new Dictionary<string, List<string>>(),
            cacheOptions
        );
        _cache.Set(
            PermissionScopesKey(userId),
            permissionScopes ?? new Dictionary<string, string>(),
            cacheOptions
        );
        _cache.Set(IsSystemProtectedKey(userId), isSystemProtectedUser, cacheOptions);

        // Always clear stale BoundGrants / PermissionRecordScopes when base cache is primed so
        // re-login, impersonation, or deactivation never inherits stale grants from an earlier snapshot.
        if (roles.Count == 0 && permissions.Count == 0)
        {
            PrimeRecordScopesAndGrants(userId, null, null, nearestDelegationBoundaryUtc);
        }
        else
        {
            _cache.Remove(PermissionRecordScopesKey(userId));
            _cache.Remove(BoundGrantsKey(userId));
        }

        _logger.LogDebug(
            "Primed permission cache for user {UserId} with {Count} permissions (SystemProtected={IsProtected})",
            userId,
            permissions.Count,
            isSystemProtectedUser
        );
    }

    /// <inheritdoc />
    public void PrimeRecordScopesAndGrants(
        Guid userId,
        IReadOnlyDictionary<string, string>? permissionRecordScopes,
        IReadOnlyList<BoundGrant>? boundGrants,
        DateTime? nearestDelegationBoundaryUtc = null
    )
    {
        var cacheOptions = CreateCacheOptions(nearestDelegationBoundaryUtc);
        _cache.Set(
            PermissionRecordScopesKey(userId),
            permissionRecordScopes
                ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            cacheOptions
        );
        _cache.Set(BoundGrantsKey(userId), boundGrants ?? Array.Empty<BoundGrant>(), cacheOptions);
    }

    /// <inheritdoc />
    public void InvalidateUser(Guid userId)
    {
        EvictLocalUserEntries(userId);
        PublishDistributedUserEpoch(userId);
        PrincipalResponseCacheHelper.InvalidateUser(_cache, userId);
        _auditHubSubscriptions?.RequestUserRevocation(userId);

        _logger.LogDebug("Invalidated permission cache for user {UserId}", userId);
    }

    /// <inheritdoc />
    public void InvalidateByRole(Guid roleId)
    {
        InvalidateAll();
        _logger.LogDebug("Invalidated all permission caches due to role {RoleId} change", roleId);
    }

    /// <inheritdoc />
    public void InvalidateAll()
    {
        EvictLocalAllEntries();
        PublishDistributedGlobalEpoch();
        PrincipalResponseCacheHelper.InvalidateAll(_cache);
        _auditHubSubscriptions?.RequestAllRevocation();
        _logger.LogInformation("Invalidated ALL user permission cache entries");
    }

    private async Task LoadAndCacheAsync(
        Guid userId,
        CancellationToken ct,
        bool requireRestrictedFields = false
    )
    {
        var singleflight = _loadLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await singleflight.WaitAsync(ct);
        try
        {
            if (
                _cache.TryGetValue(PermissionsKey(userId), out HashSet<string>? _)
                && _cache.TryGetValue(BoundGrantsKey(userId), out IReadOnlyList<BoundGrant>? _)
                && (!requireRestrictedFields || CachedRestrictedFields(userId) is not null)
            )
            {
                return;
            }

            // Create a scope since this service is singleton while repositories are scoped.
            using var scope = _serviceProvider.CreateScope();
            using var rlsScope = scope
                .ServiceProvider.GetService<IRlsElevationScope>()
                ?.Begin(
                    RlsElevationReason.IdentityResolution,
                    "UserPermissionCache.LoadAndCacheAsync"
                )
                ?? RlsElevationScope.BeginAmbient(
                    RlsElevationReason.IdentityResolution,
                    "UserPermissionCache.LoadAndCacheAsync"
                );
            var userRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var securityService = scope.ServiceProvider.GetRequiredService<IUserSecurityService>();

            var user = await userRepository.GetWithRolesAsync(userId, ct);
            if (user == null)
            {
                _logger.LogWarning(
                    "Cache miss for user {UserId} — user not found in DB",
                    userId
                );
                PrimeCache(userId, [], []);
                return;
            }

            var tenantInactive =
                user.TenantId.HasValue
                && (
                    user.Tenant == null
                    || !user.Tenant.IsActive
                    || user.Tenant.IsSuspended
                    || user.Tenant.IsDeleted
                );

            if (!user.IsActive || user.IsDeleted || tenantInactive)
            {
                _logger.LogWarning(
                    "Cache miss for user {UserId} — user or tenant is inactive/deleted, caching empty permissions",
                    userId
                );
                PrimeCache(userId, [], []);
                return;
            }

            var tokenData = securityService.ExtractTokenData(user);
            PrimeCacheWithBoundary(
                userId,
                tokenData.Roles,
                tokenData.Permissions,
                tokenData.RestrictedFields,
                tokenData.PermissionScopes,
                tokenData.IsSystemProtectedUser,
                user.NearestDelegationBoundaryUtc
            );
            PrimeRecordScopesAndGrants(
                userId,
                tokenData.PermissionRecordScopes,
                tokenData.BoundGrants,
                user.NearestDelegationBoundaryUtc
            );

            _logger.LogDebug(
                "Cache miss resolved for user {UserId} — loaded {Count} permissions from DB",
                userId,
                tokenData.Permissions.Count
            );
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load permissions from DB for user {UserId}", userId);
        }
        finally
        {
            singleflight.Release();
        }
    }
}
