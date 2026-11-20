using Core.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Shared data loader that gathers workspace, menu item, role-menu visibility,
/// override, and platform-only permission metadata and invokes <see cref="IMenuAccessEvaluator"/>.
/// </summary>
internal static class MenuAccessEvaluationLoader
{
    public static async Task<MenuAccessEvaluationResult> LoadAndEvaluateAsync(
        Guid? adminId,
        Guid? effectiveTenantId,
        Guid? claimTenantId,
        bool isSuperAdmin,
        bool isSystemProtectedAdmin,
        IEnumerable<string> permissions,
        IMenuItemRepository menuItemRepository,
        IWorkspaceRepository workspaceRepository,
        IFeatureChecker featureChecker,
        IRoleMenuItemRepository? roleMenuItemRepository,
        ITenantMenuOverrideRepository? overrideRepository,
        IAdminRepository? adminRepository,
        IAdminPermissionCache? permissionCache,
        IMenuAccessEvaluator? evaluator,
        CancellationToken ct
    )
    {
        var adminPermissions = (permissions ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var platformOnlyPermissions =
            (
                permissionCache is not null
                    ? await permissionCache.GetPlatformOnlyPermissionCodesAsync(ct)
                    : null
            ) ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var enabledWorkspaces = (await workspaceRepository.GetAllEnabledAsync(ct)) ?? [];
        var activeMenuItems = (await menuItemRepository.GetAllActiveAsync(ct)) ?? [];

        var explicitlyHiddenByRole = new HashSet<Guid>();
        if (
            adminId.HasValue
            && !isSuperAdmin
            && !isSystemProtectedAdmin
            && adminRepository is not null
            && roleMenuItemRepository is not null
        )
        {
            var admin = await adminRepository.GetWithRolesAsync(adminId.Value, ct);
            if (admin is not null)
            {
                var roleIds = admin.AdminRoles.Select(ar => ar.RoleId).Distinct().ToList();

                if (roleIds.Count > 0)
                {
                    var roleMenuItems =
                        (await roleMenuItemRepository.GetByRoleIdsAsync(roleIds, ct)) ?? [];
                    foreach (var rmi in roleMenuItems)
                    {
                        if (!rmi.IsVisible)
                        {
                            explicitlyHiddenByRole.Add(rmi.MenuItemId);
                        }
                    }
                }
            }
        }

        var overridesByMenuItemId = new Dictionary<Guid, TenantMenuOverride>();
        if (adminId.HasValue && overrideRepository is not null)
        {
            var overrides =
                (
                    await overrideRepository.GetResolvedOverridesAsync(
                        adminId.Value,
                        effectiveTenantId,
                        ct
                    )
                ) ?? [];
            foreach (var ov in overrides)
            {
                if (!overridesByMenuItemId.ContainsKey(ov.MenuItemId))
                {
                    overridesByMenuItemId[ov.MenuItemId] = ov;
                }
            }
        }

        var context = new MenuAccessEvaluationContext(
            AdminId: adminId,
            EffectiveTenantId: effectiveTenantId,
            ClaimTenantId: claimTenantId,
            IsSuperAdmin: isSuperAdmin,
            IsSystemProtectedAdmin: isSystemProtectedAdmin,
            EnabledWorkspaces: enabledWorkspaces,
            ActiveMenuItems: activeMenuItems,
            AdminPermissions: adminPermissions,
            PlatformOnlyPermissions: platformOnlyPermissions,
            ExplicitlyHiddenByRole: explicitlyHiddenByRole,
            OverridesByMenuItemId: overridesByMenuItemId,
            FeatureChecker: featureChecker
        );

        var activeEvaluator = evaluator ?? new MenuAccessEvaluator();
        return await activeEvaluator.EvaluateAsync(context, ct);
    }
}
