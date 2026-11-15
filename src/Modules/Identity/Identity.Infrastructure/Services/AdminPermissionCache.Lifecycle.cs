using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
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
        var cacheOptions = CreateCacheOptions();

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

        _logger.LogDebug(
            "Primed permission cache for admin {AdminId} with {Count} permissions (SystemProtected={IsProtected})",
            adminId,
            permissions.Count,
            isSystemProtectedAdmin
        );
    }

    /// <inheritdoc />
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

    /// <inheritdoc />
    public void InvalidateByRole(Guid roleId)
    {
        InvalidateAll();
        _logger.LogDebug("Invalidated all permission caches due to role {RoleId} change", roleId);
    }

    /// <inheritdoc />
    public void InvalidateAll()
    {
        lock (_evictionLock)
        {
            _globalEvictionSource.Cancel();
            _globalEvictionSource.Dispose();
            _globalEvictionSource = new CancellationTokenSource();
        }

        _auditHubSubscriptions?.RequestAllRevocation();
        _logger.LogInformation("Invalidated ALL admin permission cache entries");
    }

    private async Task LoadAndCacheAsync(Guid adminId, CancellationToken ct)
    {
        try
        {
            // Create a scope since this service is singleton while repositories are scoped.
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
                PrimeCache(adminId, [], []);
                return;
            }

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
        }
    }
}
