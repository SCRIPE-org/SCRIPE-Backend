using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Domain.Events;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Events;

/// <summary>
/// Handles the SubscriptionChangedEvent emitted by the Entitlements module.
/// Updates the tenant's permissions in the Identity module based on the new subscription.
/// Also auto-syncs the tenant's super admin role to have all available permissions.
/// </summary>
public sealed class SubscriptionChangedEventHandler : IDomainEventHandler<SubscriptionChangedEvent>
{
    private readonly ITenantPermissionManager _tenantPermissionManager;
    private readonly ITenantPermissionRepository _tenantPermissionRepo;
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly Core.Domain.Abstractions.IUnitOfWork _unitOfWork;
    private readonly ILogger<SubscriptionChangedEventHandler> _logger;

    public SubscriptionChangedEventHandler(
        ITenantPermissionManager tenantPermissionManager,
        ITenantPermissionRepository tenantPermissionRepo,
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        Core.Domain.Abstractions.IUnitOfWork unitOfWork,
        ILogger<SubscriptionChangedEventHandler> logger
    )
    {
        _tenantPermissionManager = tenantPermissionManager;
        _tenantPermissionRepo = tenantPermissionRepo;
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task Handle(
        DomainEventNotification<SubscriptionChangedEvent> notification,
        CancellationToken cancellationToken
    )
    {
        var @event = notification.Event;

        _logger.LogInformation(
            "Handling SubscriptionChangedEvent for Tenant {TenantId}. EditionId: {EditionId}",
            @event.TenantId,
            @event.EditionId
        );

        try
        {
            // Update cached Edition info on the Tenant Entity
            var tenant = await _tenantRepository.GetByIdAsync(@event.TenantId, cancellationToken);
            if (tenant != null)
            {
                tenant.EditionName = @event.EditionName;
                tenant.EditionEndDate = @event.EndDate;
                _tenantRepository.Update(tenant);
                // H5: Deferred save — all changes committed at end of handler in single transaction
            }

            var enabledModules = @event
                .EffectiveFeatures.Where(kvp => kvp.Value?.ToLower() == "true")
                .Select(kvp => kvp.Key.Split('.')[0])
                .Distinct()
                .ToList();

            var result = await _tenantPermissionManager.SyncPermissionsForModulesAsync(
                @event.TenantId,
                enabledModules,
                @event.EffectiveFeatures,
                @event.AssignedByAdminId, // Admin who assigned the edition
                cancellationToken
            );

            _logger.LogInformation(
                "Successfully updated permissions for Tenant {TenantId} based on new subscription. Added: {Added}, Removed: {Removed}",
                @event.TenantId,
                result.Added,
                result.Removed
            );

            // ── Bundle Expansion Processing ──
            if (@event.BundleExpansions?.Count > 0)
            {
                var allGrantCodes = @event
                    .BundleExpansions.SelectMany(b => b.GrantPermissionCodes)
                    .ToHashSet();
                var allDenyCodes = @event
                    .BundleExpansions.SelectMany(b => b.DenyPermissionCodes)
                    .ToHashSet();

                // Deny trumps grant across all bundles
                allGrantCodes.ExceptWith(allDenyCodes);

                var bundleResult = await _tenantPermissionManager.SyncBundlePermissionsAsync(
                    @event.TenantId,
                    allGrantCodes,
                    allDenyCodes,
                    @event.AssignedByAdminId, // Admin who assigned the edition
                    cancellationToken
                );

                _logger.LogInformation(
                    "Bundle expansion for Tenant {TenantId}: +{Added} -{Removed} from {BundleCount} bundles",
                    @event.TenantId,
                    bundleResult.Added,
                    bundleResult.Removed,
                    @event.BundleExpansions.Count
                );
            }

            // ══════════════════════════════════════════════════════════════════
            //  AUTO-SYNC SUPER ADMIN ROLE PERMISSIONS
            //  After syncing TenantPermissions, grant ALL tenant permissions
            //  to the tenant's super admin role.
            // ══════════════════════════════════════════════════════════════════
            await SyncSuperAdminRolePermissionsAsync(@event.TenantId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error updating permissions for Tenant {TenantId} during SubscriptionChangedEvent processing.",
                @event.TenantId
            );

            // Re-throw to let MediatR or the outbox handle it, depending on the architecture
            throw;
        }
    }

    /// <summary>
    /// Auto-syncs the tenant's super admin role to have ALL tenant permissions.
    /// Pattern: find role → unlock → nuke old perms → add all new → lock.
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

        // Get all tenant permission IDs (the full pool)
        var tenantPermissionIds = await _tenantPermissionRepo.GetPermissionIdsForTenantAsync(
            tenantId,
            ct
        );
        var permIdList = tenantPermissionIds.ToList();

        // Unlock → Nuke → Add → Lock
        // 1. Unlock the role so Guardian triggers don't block permission changes
        var trackedRole = await _roleRepository.GetByIdAsync(superAdminRole.Id, ct);
        if (trackedRole == null)
            return;

        trackedRole.IsPermissionLocked = false;
        await _unitOfWork.SaveChangesAsync(ct);

        // 2. Remove all existing role permissions
        await _roleRepository.RemoveAllPermissionsDirectAsync(superAdminRole.Id, ct);

        // 3. Add all tenant permissions to the super admin role
        if (permIdList.Count > 0)
        {
            var newRolePermissions = permIdList.Select(permId => new RolePermission
            {
                Id = Guid.NewGuid(),
                RoleId = superAdminRole.Id,
                PermissionId = permId,
                ScopeOverride = "hierarchy", // Super admin sees all children
                RestrictedFieldsJson = "[]",
            });

            await _roleRepository.AddPermissionsDirectAsync(newRolePermissions, ct);
        }

        // 4. Re-lock the role
        trackedRole.IsPermissionLocked = true;
        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Synced super admin role for Tenant {TenantId}: {Count} permissions assigned",
            tenantId,
            permIdList.Count
        );
    }
}
