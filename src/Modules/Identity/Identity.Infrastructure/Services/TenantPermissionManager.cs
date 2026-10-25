using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Identity-side implementation of the cross-module ITenantPermissionManager interface.
/// Syncs a tenant's permission pool based on edition-enabled modules.
///
/// Strategy: additive merge — adds missing module perms, removes excess perms from
/// modules no longer enabled. Manually assigned permissions (no RequiredModule) are preserved.
/// </summary>
public sealed class TenantPermissionManager : ITenantPermissionManager
{
    private readonly ITenantPermissionRepository _tenantPermRepo;
    private readonly IPermissionRepository _permissionRepo;
    private readonly IRolePermissionRepository _rolePermissionRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<TenantPermissionManager> _logger;

    public TenantPermissionManager(
        ITenantPermissionRepository tenantPermRepo,
        IPermissionRepository permissionRepo,
        IRolePermissionRepository rolePermissionRepo,
        IUnitOfWork unitOfWork,
        ILogger<TenantPermissionManager> logger
    )
    {
        _tenantPermRepo = tenantPermRepo;
        _permissionRepo = permissionRepo;
        _rolePermissionRepo = rolePermissionRepo;
        _unitOfWork = unitOfWork;
        _logger = logger;
    }

    public async Task<(int Added, int Removed)> SyncPermissionsForModulesAsync(
        Guid tenantId,
        IEnumerable<string> enabledModules,
        IReadOnlyDictionary<string, string> effectiveFeatures,
        Guid assignedByAdminId,
        CancellationToken ct = default
    )
    {
        var moduleList = enabledModules.ToList();

        // 1. Get all permissions for enabled modules WITH their RequiredFeature tag
        var permsWithFeatures = await _permissionRepo.GetByModulesWithFeaturesAsync(moduleList, ct);

        // 2. Filter by RequiredFeature — only grant if feature is enabled or RequiredFeature is null.
        // PlatformOnly permissions are NEVER granted here regardless of feature/module match — they
        // manage data across ALL tenants (billing dashboard, cross-tenant subscription management,
        // the platform's own CRM, etc.) and must stay reachable only via an explicit platform-admin
        // role assignment, never through a tenant's own edition/feature flags.
        var targetPermissionIds = new HashSet<Guid>();
        foreach (var (permId, requiredFeature, platformOnly) in permsWithFeatures)
        {
            if (platformOnly)
            {
                continue;
            }

            if (requiredFeature is null)
            {
                // No feature gate — grant if module is enabled (backward compat)
                targetPermissionIds.Add(permId);
            }
            else if (
                effectiveFeatures.TryGetValue(requiredFeature, out var featureValue)
                && featureValue.Equals("true", StringComparison.OrdinalIgnoreCase)
            )
            {
                // Feature is explicitly enabled
                targetPermissionIds.Add(permId);
            }
            // else: feature is false/missing → do NOT grant this permission
        }

        // 3. Get all module-tagged permission IDs (for all modules, to know what to remove)
        var allModulePermissionIds = await _permissionRepo.GetAllModuleTaggedIdsAsync(ct);
        var allModulePermSet = new HashSet<Guid>(allModulePermissionIds);

        // 4. Get currently assigned permission IDs for the tenant
        var currentPermIds = await _tenantPermRepo.GetPermissionIdsForTenantAsync(tenantId, ct);
        var currentSet = new HashSet<Guid>(currentPermIds);

        // 5. Calculate adds (in target but not in current)
        var toAdd = targetPermissionIds.Except(currentSet).ToList();

        // 6. Calculate removes (in current AND in allModulePerms but NOT in target)
        //    We only remove permissions that belong to a module — never touch manually assigned ones
        var toRemove = currentSet
            .Where(id => allModulePermSet.Contains(id) && !targetPermissionIds.Contains(id))
            .ToList();

        // 7. Add missing permissions
        if (toAdd.Count > 0)
        {
            // Check for soft-deleted ones that can be resurrected
            var allIncludingDeleted = await _tenantPermRepo.GetAllIncludingDeletedAsync(
                tenantId,
                ct
            );
            var deletedMap = allIncludingDeleted
                .Where(tp => tp.IsDeleted)
                .ToDictionary(tp => tp.PermissionId);

            var newPerms = new List<TenantPermission>();
            foreach (var permId in toAdd)
            {
                if (deletedMap.TryGetValue(permId, out var deletedPerm))
                {
                    // Resurrect
                    deletedPerm.IsDeleted = false;
                    deletedPerm.DeletedAt = null;
                    deletedPerm.AssignedBy = assignedByAdminId;
                    deletedPerm.AssignedAt = DateTime.UtcNow;
                }
                else
                {
                    newPerms.Add(
                        new TenantPermission
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            PermissionId = permId,
                            AssignedBy = assignedByAdminId,
                            AssignedAt = DateTime.UtcNow,
                            IsActive = true,
                        }
                    );
                }
            }

            if (newPerms.Count > 0)
                await _tenantPermRepo.AddRangeAsync(newPerms, ct);
        }

        // 8. Remove excess permissions from tenant capability pool.
        // Role assignments are preserved so tenant-defined custom roles retain their configuration across
        // downgrades. Ineligible permissions are rendered ineffective at runtime via AdminSecurityService
        // and AdminPermissionCache (fail-closed intersection).
        if (toRemove.Count > 0)
        {
            await _tenantPermRepo.HardDeletePermissionsFromTenantsAsync([tenantId], toRemove, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Permission sync for tenant {TenantId}: +{Added} -{Removed} (modules: {Modules})",
            tenantId,
            toAdd.Count,
            toRemove.Count,
            string.Join(", ", moduleList)
        );

        return (toAdd.Count, toRemove.Count);
    }

    /// <inheritdoc />
    public async Task<(int Added, int Removed)> SyncBundlePermissionsAsync(
        Guid tenantId,
        IReadOnlySet<string> grantCodes,
        IReadOnlySet<string> denyCodes,
        Guid assignedByAdminId,
        CancellationToken ct = default
    )
    {
        // 1. Resolve permission codes to IDs
        var grantIds =
            grantCodes.Count > 0
                ? new HashSet<Guid>(await _permissionRepo.GetIdsByCodesAsync(grantCodes, ct))
                : new HashSet<Guid>();

        var denyIds =
            denyCodes.Count > 0
                ? new HashSet<Guid>(await _permissionRepo.GetIdsByCodesAsync(denyCodes, ct))
                : new HashSet<Guid>();

        // 2. Deny trumps grant — any permission in both sets is treated as denied
        grantIds.ExceptWith(denyIds);

        // 2b. Never grant a PlatformOnly permission through a bundle either — same invariant as
        // SyncPermissionsForModulesAsync above. A bundle is platform-admin-authored, but its grant
        // codes are free-text and could reference a platform-only permission by mistake; this is
        // the single choke point that must hold regardless of how a tenant's role pool is populated.
        if (grantIds.Count > 0)
        {
            var grantPermissions = await _permissionRepo.GetByIdsAsync(grantIds, ct);
            var platformOnlyIds = grantPermissions.Where(p => p.PlatformOnly).Select(p => p.Id);
            grantIds.ExceptWith(platformOnlyIds);
        }

        // 3. Get currently assigned permission IDs for the tenant
        var currentPermIds = await _tenantPermRepo.GetPermissionIdsForTenantAsync(tenantId, ct);
        var currentSet = new HashSet<Guid>(currentPermIds);

        // 4. Calculate adds (in grant set but not already assigned)
        var toAdd = grantIds.Except(currentSet).ToList();

        // 5. Calculate removes (in deny set AND currently assigned)
        var toRemove = denyIds.Intersect(currentSet).ToList();

        // 6. Add missing permissions
        if (toAdd.Count > 0)
        {
            var allIncludingDeleted = await _tenantPermRepo.GetAllIncludingDeletedAsync(
                tenantId,
                ct
            );
            var deletedMap = allIncludingDeleted
                .Where(tp => tp.IsDeleted)
                .ToDictionary(tp => tp.PermissionId);

            var newPerms = new List<TenantPermission>();
            foreach (var permId in toAdd)
            {
                if (deletedMap.TryGetValue(permId, out var deletedPerm))
                {
                    deletedPerm.IsDeleted = false;
                    deletedPerm.DeletedAt = null;
                    deletedPerm.AssignedBy = assignedByAdminId;
                    deletedPerm.AssignedAt = DateTime.UtcNow;
                }
                else
                {
                    newPerms.Add(
                        new TenantPermission
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            PermissionId = permId,
                            AssignedBy = assignedByAdminId,
                            AssignedAt = DateTime.UtcNow,
                            IsActive = true,
                        }
                    );
                }
            }

            if (newPerms.Count > 0)
                await _tenantPermRepo.AddRangeAsync(newPerms, ct);
        }

        // 7. Remove denied permissions from tenant capability pool.
        // Role configurations are preserved; runtime evaluation strictly enforces active tenant entitlements.
        if (toRemove.Count > 0)
        {
            await _tenantPermRepo.HardDeletePermissionsFromTenantsAsync([tenantId], toRemove, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Bundle permission sync for tenant {TenantId}: +{Added} -{Removed} (grant codes: {GrantCount}, deny codes: {DenyCount})",
            tenantId,
            toAdd.Count,
            toRemove.Count,
            grantCodes.Count,
            denyCodes.Count
        );

        return (toAdd.Count, toRemove.Count);
    }
}
