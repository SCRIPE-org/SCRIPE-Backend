using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Identity-side implementation of <see cref="ITenantPermissionManager"/>.
/// Syncs a tenant's permission pool based on edition-enabled modules and permission bundles.
/// </summary>
public sealed class TenantPermissionManager : ITenantPermissionManager
{
    private readonly ITenantPermissionRepository _tenantPermRepo;
    private readonly IPermissionRepository _permissionRepo;
    private readonly IRolePermissionRepository _rolePermissionRepo;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogger<TenantPermissionManager> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TenantPermissionManager"/> class.
    /// </summary>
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

    /// <inheritdoc />
    public async Task<(int Added, int Removed)> SyncPermissionsForModulesAsync(
        Guid tenantId,
        IEnumerable<string> enabledModules,
        IReadOnlyDictionary<string, string> effectiveFeatures,
        Guid assignedByAdminId,
        CancellationToken ct = default
    )
    {
        var moduleList = enabledModules.ToList();
        var permsWithFeatures = await _permissionRepo.GetByModulesWithFeaturesAsync(moduleList, ct);

        // PlatformOnly permissions are excluded regardless of feature/module flags.
        var targetPermissionIds = new HashSet<Guid>();
        foreach (var (permId, requiredFeature, platformOnly) in permsWithFeatures)
        {
            if (platformOnly)
                continue;

            if (
                requiredFeature is null
                || (
                    effectiveFeatures.TryGetValue(requiredFeature, out var featureValue)
                    && featureValue.Equals("true", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                targetPermissionIds.Add(permId);
            }
        }

        var allModulePermSet = new HashSet<Guid>(
            await _permissionRepo.GetAllModuleTaggedIdsAsync(ct)
        );
        var currentSet = new HashSet<Guid>(
            await _tenantPermRepo.GetPermissionIdsForTenantAsync(tenantId, ct)
        );

        var toAdd = targetPermissionIds.Except(currentSet).ToList();
        var toRemove = currentSet
            .Where(id => allModulePermSet.Contains(id) && !targetPermissionIds.Contains(id))
            .ToList();

        await ApplyPermissionSyncChangesAsync(tenantId, assignedByAdminId, toAdd, toRemove, ct);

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
        var grantIds =
            grantCodes.Count > 0
                ? new HashSet<Guid>(await _permissionRepo.GetIdsByCodesAsync(grantCodes, ct))
                : new HashSet<Guid>();

        var denyIds =
            denyCodes.Count > 0
                ? new HashSet<Guid>(await _permissionRepo.GetIdsByCodesAsync(denyCodes, ct))
                : new HashSet<Guid>();

        grantIds.ExceptWith(denyIds);

        if (grantIds.Count > 0)
        {
            var grantPermissions = await _permissionRepo.GetByIdsAsync(grantIds, ct);
            grantIds.ExceptWith(grantPermissions.Where(p => p.PlatformOnly).Select(p => p.Id));
        }

        var currentSet = new HashSet<Guid>(
            await _tenantPermRepo.GetPermissionIdsForTenantAsync(tenantId, ct)
        );
        var toAdd = grantIds.Except(currentSet).ToList();
        var toRemove = denyIds.Intersect(currentSet).ToList();

        await ApplyPermissionSyncChangesAsync(tenantId, assignedByAdminId, toAdd, toRemove, ct);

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

    private async Task ApplyPermissionSyncChangesAsync(
        Guid tenantId,
        Guid assignedByAdminId,
        IReadOnlyCollection<Guid> toAdd,
        IReadOnlyCollection<Guid> toRemove,
        CancellationToken ct
    )
    {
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

        if (toRemove.Count > 0)
            await _tenantPermRepo.HardDeletePermissionsFromTenantsAsync([tenantId], toRemove, ct);

        await _unitOfWork.SaveChangesAsync(ct);
    }
}
