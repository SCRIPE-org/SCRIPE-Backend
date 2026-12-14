using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Events;
using Core.Application.Localization;
using Core.Domain.Entities;
using Core.Domain.Events;
using Core.Domain.RowLevelSecurity;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Partial implementation of <see cref="UpdateTenantPermissionsCommandHandler"/>.
/// </summary>
public sealed partial class UpdateTenantPermissionsCommandHandler
{
    private async Task<Result> ApplyAndCascadePermissionChangesAsync(
        Identity.Domain.Entities.Tenant tenant,
        Guid tenantId,
        List<Guid> requestedPermissionIds,
        IReadOnlyList<Permission> requestedPermissions,
        CancellationToken ct
    )
    {
        // Caller authorization (tenants.update, CanAccessTenant, accessibleTenantIds, guardian,
        // and permission-escalation checks) has already passed in Handle(). Elevate the
        // cross-tenant TenantPermission/RolePermission mutation and descendant cascade.
        using var rlsScope = _rlsElevation?.Begin(
            RlsElevationReason.PlatformCrossTenant,
            "UpdateTenantPermissions.ApplyAndCascade"
        );
        var existingTenantPermissions = await _tenantPermissionRepository.GetByTenantIdAsync(
            tenantId,
            ct
        );
        var existingPermissionIds = existingTenantPermissions
            .Select(tp => tp.PermissionId)
            .ToHashSet();

        var addedCount = requestedPermissionIds.Except(existingPermissionIds).Count();
        var removedPermissionIds = existingPermissionIds.Except(requestedPermissionIds).ToList();

        int cascadedFromRoles = 0;
        int cascadedFromDescendants = 0;
        var affectedDescendantTenantIds = new List<Guid>();
        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(
                async txCt =>
                {
                    (cascadedFromRoles, cascadedFromDescendants, affectedDescendantTenantIds) =
                        await CascadeRevocationsAsync(tenantId, removedPermissionIds, txCt);

                    // Hard-delete all existing tenant permissions (including soft-deleted ghosts) and re-insert.
                    await _tenantPermissionRepository.RemoveAllDirectAsync(tenantId, txCt);

                    if (requestedPermissionIds.Count > 0)
                    {
                        var assignedAt = DateTime.UtcNow;
                        var newTenantPermissions = requestedPermissionIds
                            .Select(permId => new TenantPermission
                            {
                                TenantId = tenantId,
                                PermissionId = permId,
                                AssignedBy = _currentUser.Id ?? Guid.Empty,
                                AssignedAt = assignedAt,
                            })
                            .ToList();

                        await _tenantPermissionRepository.AddRangeAsync(newTenantPermissions, txCt);
                    }

                    tenant.AdvanceRowVersion();
                    await _unitOfWork.SaveChangesAsync(txCt);
                },
                ct
            );
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The tenant record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        await PublishAuditAndEventsAsync(
            tenantId,
            tenant.Name,
            requestedPermissionIds,
            requestedPermissions,
            existingPermissionIds,
            removedPermissionIds,
            addedCount,
            cascadedFromRoles,
            cascadedFromDescendants,
            affectedDescendantTenantIds,
            ct
        );

        return Result.Success();
    }

    private async Task<(
        int RolesRemoved,
        int DescendantsRemoved,
        List<Guid> AffectedDescendantTenantIds
    )> CascadeRevocationsAsync(Guid tenantId, List<Guid> removedPermissionIds, CancellationToken ct)
    {
        var cascadedFromRoles = 0;
        var cascadedFromDescendants = 0;
        var affectedDescendants = new List<Guid>();
        if (removedPermissionIds.Count == 0)
            return (0, 0, affectedDescendants);

        cascadedFromRoles =
            await _rolePermissionRepository.HardDeletePermissionsFromTenantRolesAsync(
                new[] { tenantId },
                removedPermissionIds,
                ct
            );

        var currentLevelParentIds = new List<Guid> { tenantId };
        while (true)
        {
            var childIds = await _tenantRepository.GetDirectChildIdsAsync(
                currentLevelParentIds,
                ct
            );
            if (childIds.Count == 0)
                break;

            var affectedIds =
                await _tenantPermissionRepository.FilterTenantIdsHavingAnyPermissionsAsync(
                    childIds,
                    removedPermissionIds,
                    ct
                );
            if (affectedIds.Count == 0)
                break;

            cascadedFromRoles +=
                await _rolePermissionRepository.HardDeletePermissionsFromTenantRolesAsync(
                    affectedIds,
                    removedPermissionIds,
                    ct
                );

            cascadedFromDescendants +=
                await _tenantPermissionRepository.HardDeletePermissionsFromTenantsAsync(
                    affectedIds,
                    removedPermissionIds,
                    ct
                );

            affectedDescendants.AddRange(affectedIds);
            currentLevelParentIds = affectedIds.ToList();
        }

        return (cascadedFromRoles, cascadedFromDescendants, affectedDescendants);
    }

    private async Task PublishAuditAndEventsAsync(
        Guid tenantId,
        string tenantName,
        List<Guid> requestedPermissionIds,
        IReadOnlyList<Permission> requestedPermissions,
        HashSet<Guid> existingPermissionIds,
        List<Guid> removedPermissionIds,
        int addedCount,
        int cascadedFromRoles,
        int cascadedFromDescendants,
        IReadOnlyList<Guid> affectedDescendantTenantIds,
        CancellationToken ct
    )
    {
        await _auditService.LogSecurityEventAsync(
            AuditEventTypes.TenantPermissionsUpdated,
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    TenantId = tenantId,
                    TenantName = tenantName,
                    Added = addedCount,
                    Removed = removedPermissionIds.Count,
                    CascadedRolePermissionsRemoved = cascadedFromRoles,
                    CascadedDescendantPermissionsRemoved = cascadedFromDescendants,
                }
            ),
            ct
        );

        _permissionCache.InvalidateAll();

        if (_cacheService is not null)
        {
            await _cacheService.RemoveByPrefixAsync(
                TenantCacheScope.BuildScopedPrefix(tenantId, "Permissions:"),
                ct
            );
            foreach (var childId in affectedDescendantTenantIds.Distinct())
            {
                await _cacheService.RemoveByPrefixAsync(
                    TenantCacheScope.BuildScopedPrefix(childId, "Permissions:"),
                    ct
                );
            }
        }

        IReadOnlyList<Permission> removedPermissions =
            removedPermissionIds.Count == 0
                ? Array.Empty<Permission>()
                : await _permissionRepository.GetByIdsAsync(removedPermissionIds, ct);
        var eventPermissionLookup = requestedPermissions
            .Concat(removedPermissions)
            .GroupBy(p => p.Id)
            .ToDictionary(g => g.Key, g => g.First());

        var addedCodes = requestedPermissionIds
            .Except(existingPermissionIds)
            .Select(id =>
                eventPermissionLookup.TryGetValue(id, out var p) ? p.PermissionCode : null
            )
            .Where(c => c != null)
            .Select(c => c!)
            .ToList();
        var removedCodes = removedPermissionIds
            .Select(id =>
                eventPermissionLookup.TryGetValue(id, out var p) ? p.PermissionCode : null
            )
            .Where(c => c != null)
            .Select(c => c!)
            .ToList();

        await _publisher.Publish(
            new DomainEventNotification<TenantPermissionsChangedEvent>(
                new TenantPermissionsChangedEvent(
                    TenantId: tenantId,
                    AddedPermissions: addedCodes,
                    RemovedPermissions: removedCodes,
                    ChangedByAdminId: _currentUser.Id ?? Guid.Empty
                )
            ),
            ct
        );
    }
}
