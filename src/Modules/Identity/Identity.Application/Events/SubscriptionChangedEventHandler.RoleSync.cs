using Core.Application.Authorization;
using Core.Domain.RowLevelSecurity;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Super-admin role permission synchronization helpers for <see cref="SubscriptionChangedEventHandler"/>.
/// </summary>
public sealed partial class SubscriptionChangedEventHandler
{
    private IDisposable? BeginSubscriptionSyncScope() =>
        _rlsElevation?.Begin(
            RlsElevationReason.PlatformCrossTenant,
            "SubscriptionChangedEventHandler.Handle"
        );

    /// <summary>
    /// Auto-syncs the tenant's super admin role to have ALL tenant permissions and returns
    /// its identifier when present so platform-scoped role caches can be targeted.
    /// Pattern: find role -> unlock -> nuke old perms -> add all new -> lock.
    /// </summary>
    private async Task<Guid?> SyncSuperAdminRolePermissionsAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        var superAdminRole = await _roleRepository.GetTenantSuperAdminRoleAsync(tenantId, ct);
        if (superAdminRole == null)
        {
            _logger.LogWarning(
                "No super admin role found for Tenant {TenantId} — skipping role permission sync",
                tenantId
            );
            return null;
        }

        var tenantPermissionIds = await _tenantPermissionRepo.GetPermissionIdsForTenantAsync(
            tenantId,
            ct
        );
        var permIdList = tenantPermissionIds.ToList();

        var trackedRole = await _roleRepository.GetByIdIgnoringFiltersAsync(superAdminRole.Id, ct);
        if (trackedRole == null)
            return superAdminRole.Id;

        trackedRole.IsPermissionLocked = false;
        await _unitOfWork.SaveChangesAsync(ct);

        await _roleRepository.RemoveAllPermissionsDirectAsync(superAdminRole.Id, ct);

        if (permIdList.Count > 0)
        {
            var newRolePermissions = permIdList.Select(permId => new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = superAdminRole.Id,
                PermissionId = permId,
                ScopeOverride = "hierarchy",
                RecordScope = RecordScopeNames.TenantAll,
                RestrictedFieldsJson = null,
            });

            await _roleRepository.AddPermissionsDirectAsync(newRolePermissions, ct);
        }

        trackedRole.IsPermissionLocked = true;
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Synced super admin role for Tenant {TenantId}: {Count} permissions assigned",
            tenantId,
            permIdList.Count
        );

        return superAdminRole.Id;
    }

    private async Task InvalidateSubscriptionCachesAsync(
        Guid tenantId,
        Guid? superAdminRoleId,
        CancellationToken ct
    )
    {
        var affectedRoleIds = await CollectAffectedRoleIdsAsync(tenantId, superAdminRoleId, ct);
        _permissionCache.InvalidateAll();
        await SubscriptionCacheInvalidationHelper.InvalidateTenantSubscriptionCachesAsync(
            tenantId,
            descendantIds: null,
            _cacheService,
            _navCacheStampService,
            _staticCatalogInvalidator,
            ct,
            affectedRoleIds,
            _idEncryption
        );
        if (_verifiedOriginEvaluator is not null)
        {
            await _verifiedOriginEvaluator.EvictTenantDomainsAsync(tenantId, ct);
        }
    }

    private async Task<IReadOnlyList<Guid>> CollectAffectedRoleIdsAsync(
        Guid tenantId,
        Guid? superAdminRoleId,
        CancellationToken ct
    )
    {
        var roleIds = new HashSet<Guid>();
        if (superAdminRoleId is Guid saRoleId && saRoleId != Guid.Empty)
        {
            roleIds.Add(saRoleId);
        }

        var tenantRoleIds = await _roleRepository.GetIdsByTenantIgnoringFiltersAsync(tenantId, ct);
        if (tenantRoleIds is { Count: > 0 })
        {
            foreach (var id in tenantRoleIds)
            {
                if (id != Guid.Empty)
                    roleIds.Add(id);
            }
        }

        if (roleIds.Count == 0)
        {
            var tenantRoles = await _roleRepository.GetByTenantAsync(tenantId, ct);
            if (tenantRoles is { Count: > 0 })
            {
                foreach (var role in tenantRoles)
                {
                    if (role.Id != Guid.Empty)
                        roleIds.Add(role.Id);
                }
            }

            if (superAdminRoleId is null)
            {
                var superAdminRole = await _roleRepository.GetTenantSuperAdminRoleAsync(
                    tenantId,
                    ct
                );
                if (superAdminRole is not null && superAdminRole.Id != Guid.Empty)
                    roleIds.Add(superAdminRole.Id);
            }
        }

        return roleIds.Count > 0 ? roleIds.ToList() : Array.Empty<Guid>();
    }
}
