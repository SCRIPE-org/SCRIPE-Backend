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
    /// Auto-syncs the tenant's super admin role to have ALL tenant permissions.
    /// Pattern: find role -> unlock -> nuke old perms -> add all new -> lock.
    /// </summary>
    private async Task SyncSuperAdminRolePermissionsAsync(Guid tenantId, CancellationToken ct)
    {
        var superAdminRole = await _roleRepository.GetTenantSuperAdminRoleAsync(tenantId, ct);
        if (superAdminRole == null)
        {
            _logger.LogWarning(
                "No super admin role found for Tenant {TenantId} — skipping role permission sync",
                tenantId
            );
            return;
        }

        var tenantPermissionIds = await _tenantPermissionRepo.GetPermissionIdsForTenantAsync(
            tenantId,
            ct
        );
        var permIdList = tenantPermissionIds.ToList();

        var trackedRole = await _roleRepository.GetByIdIgnoringFiltersAsync(superAdminRole.Id, ct);
        if (trackedRole == null)
            return;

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
    }
}
