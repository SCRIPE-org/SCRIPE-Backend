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
/// Cache read probes, priming, invalidation, and background hydration for <see cref="AdminPermissionCache"/>.
/// </summary>
public sealed partial class AdminPermissionCache
{
    /// <inheritdoc />
    public bool TryGetCachedPermissions(Guid adminId, out HashSet<string>? permissions) =>
        _cache.TryGetValue(PermissionsKey(adminId), out permissions) && permissions != null;

    /// <inheritdoc />
    public bool TryGetCachedRoles(Guid adminId, out IReadOnlyList<string>? roles) =>
        _cache.TryGetValue(RolesKey(adminId), out roles) && roles != null;

    /// <inheritdoc />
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

    /// <inheritdoc />
    public bool TryGetCachedDefaultTenantId(out Guid? tenantId) =>
        _cache.TryGetValue(DefaultTenantKey, out tenantId);

    /// <inheritdoc />
    public void PrimeCache(
        Guid adminId,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions,
        IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
        IReadOnlyDictionary<string, string>? permissionScopes = null,
        bool isSystemProtectedAdmin = false
    )
    {
        PendingDelegationBoundaries.TryRemove(adminId, out var recordedBoundary);
        PrimeCacheWithBoundary(
            adminId,
            roles,
            permissions,
            restrictedFields,
            permissionScopes,
            isSystemProtectedAdmin,
            recordedBoundary == default ? null : recordedBoundary
        );
    }

    /// <summary>
    /// Primes the permission cache for an admin while clamping entry TTL to an upcoming
    /// delegation or break-glass boundary timestamp.
    /// </summary>
    public void PrimeCacheWithBoundary(
        Guid adminId,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions,
        IReadOnlyDictionary<string, List<string>>? restrictedFields = null,
        IReadOnlyDictionary<string, string>? permissionScopes = null,
        bool isSystemProtectedAdmin = false,
        DateTime? nearestDelegationBoundaryUtc = null
    )
    {
        var cacheOptions = CreateCacheOptions(nearestDelegationBoundaryUtc);

        _cache.Set(
            PermissionsKey(adminId),
            new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase),
            cacheOptions
        );
        _cache.Set(RolesKey(adminId), roles, cacheOptions);
        _cache.Set(
            RestrictedFieldsKey(adminId),
            restrictedFields ?? new Dictionary<string, List<string>>(),
            cacheOptions
        );
        _cache.Set(
            PermissionScopesKey(adminId),
            permissionScopes ?? new Dictionary<string, string>(),
            cacheOptions
        );
        _cache.Set(IsSystemProtectedKey(adminId), isSystemProtectedAdmin, cacheOptions);

        // Always clear stale BoundGrants / PermissionRecordScopes when base cache is primed so
        // re-login, impersonation, or deactivation never inherits stale grants from an earlier snapshot.
        if (roles.Count == 0 && permissions.Count == 0)
        {
            PrimeRecordScopesAndGrants(adminId, null, null, nearestDelegationBoundaryUtc);
        }
        else
        {
            _cache.Remove(PermissionRecordScopesKey(adminId));
            _cache.Remove(BoundGrantsKey(adminId));
        }

        _logger.LogDebug(
            "Primed permission cache for admin {AdminId} with {Count} permissions (SystemProtected={IsProtected})",
            adminId,
            permissions.Count,
            isSystemProtectedAdmin
        );
    }

    /// <inheritdoc />
    public void PrimeRecordScopesAndGrants(
        Guid adminId,
        IReadOnlyDictionary<string, string>? permissionRecordScopes,
        IReadOnlyList<BoundGrant>? boundGrants,
        DateTime? nearestDelegationBoundaryUtc = null
    )
    {
        var cacheOptions = CreateCacheOptions(nearestDelegationBoundaryUtc);
        _cache.Set(
            PermissionRecordScopesKey(adminId),
            permissionRecordScopes
                ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            cacheOptions
        );
        _cache.Set(BoundGrantsKey(adminId), boundGrants ?? Array.Empty<BoundGrant>(), cacheOptions);
    }

    /// <inheritdoc />
    public void InvalidateAdmin(Guid adminId)
    {
        EvictLocalAdminEntries(adminId);
        PublishDistributedAdminEpoch(adminId);
        PrincipalResponseCacheHelper.InvalidateAdmin(_cache, adminId);
        _auditHubSubscriptions?.RequestAdminRevocation(adminId);

        _logger.LogDebug("Invalidated permission cache for admin {AdminId}", adminId);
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
        _logger.LogInformation("Invalidated ALL admin permission cache entries");
    }

    private async Task LoadAndCacheAsync(
        Guid adminId,
        CancellationToken ct,
        bool requireRestrictedFields = false
    )
    {
        var singleflight = _loadLocks.GetOrAdd(adminId, _ => new SemaphoreSlim(1, 1));
        await singleflight.WaitAsync(ct);
        try
        {
            if (
                _cache.TryGetValue(PermissionsKey(adminId), out HashSet<string>? _)
                && _cache.TryGetValue(BoundGrantsKey(adminId), out IReadOnlyList<BoundGrant>? _)
                && (!requireRestrictedFields || CachedRestrictedFields(adminId) is not null)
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
                    "AdminPermissionCache.LoadAndCacheAsync"
                )
                ?? RlsElevationScope.BeginAmbient(
                    RlsElevationReason.IdentityResolution,
                    "AdminPermissionCache.LoadAndCacheAsync"
                );
            var adminRepository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var securityService = scope.ServiceProvider.GetRequiredService<IUserSecurityService>();

            var admin = await adminRepository.GetWithRolesAsync(adminId, ct);
            if (admin == null)
            {
                _logger.LogWarning(
                    "Cache miss for admin {AdminId} — admin not found in DB",
                    adminId
                );
                PrimeCache(adminId, [], []);
                return;
            }

            var tenantInactive =
                admin.TenantId.HasValue
                && (
                    admin.Tenant == null
                    || !admin.Tenant.IsActive
                    || admin.Tenant.IsSuspended
                    || admin.Tenant.IsDeleted
                );

            if (!admin.IsActive || admin.IsDeleted || tenantInactive)
            {
                _logger.LogWarning(
                    "Cache miss for admin {AdminId} — admin or tenant is inactive/deleted, caching empty permissions",
                    adminId
                );
                PrimeCache(adminId, [], []);
                return;
            }

            var tokenData = securityService.ExtractTokenData(admin);
            PrimeCacheWithBoundary(
                adminId,
                tokenData.Roles,
                tokenData.Permissions,
                tokenData.RestrictedFields,
                tokenData.PermissionScopes,
                tokenData.IsSystemProtectedAdmin,
                admin.NearestDelegationBoundaryUtc
            );
            PrimeRecordScopesAndGrants(
                adminId,
                tokenData.PermissionRecordScopes,
                tokenData.BoundGrants,
                admin.NearestDelegationBoundaryUtc
            );

            _logger.LogDebug(
                "Cache miss resolved for admin {AdminId} — loaded {Count} permissions from DB",
                adminId,
                tokenData.Permissions.Count
            );
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load permissions from DB for admin {AdminId}", adminId);
        }
        finally
        {
            singleflight.Release();
        }
    }
}
