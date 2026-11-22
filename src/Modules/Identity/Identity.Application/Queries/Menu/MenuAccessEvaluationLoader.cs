using Core.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Shared data loader that gathers workspace, menu item, role-menu visibility,
/// override, scoped active roles, and platform-only permission metadata and invokes <see cref="IMenuAccessEvaluator"/>.
/// </summary>
internal static partial class MenuAccessEvaluationLoader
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
        CancellationToken ct,
        bool isMembershipContext = false,
        ITenantMembershipRepository? membershipRepository = null,
        IRoleRepository? roleRepository = null,
        bool includeScopedRoles = false,
        ITenantHierarchyService? tenantHierarchyService = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        IAdminWorkspaceEntryPreferenceRepository? adminWorkspaceEntryPreferenceRepository = null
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

        var (loadedAdmin, scopedRoles, explicitlyHiddenByRole) =
            await LoadScopedRolesAndHiddenAsync(
                adminId,
                effectiveTenantId,
                claimTenantId,
                isSuperAdmin,
                isSystemProtectedAdmin,
                isMembershipContext,
                includeScopedRoles,
                adminRepository,
                roleMenuItemRepository,
                membershipRepository,
                roleRepository,
                tenantHierarchyService,
                ct
            );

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
        var result = await activeEvaluator.EvaluateAsync(context, ct);
        var activeMenuSlugs = activeMenuItems
            .Where(m => !string.IsNullOrWhiteSpace(m.Slug))
            .Select(m => m.Slug)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var (rolePolicies, adminEntryPrefs) = await LoadWorkspaceEntryRulesAsync(
            adminId,
            effectiveTenantId,
            scopedRoles,
            roleWorkspaceEntryPolicyRepository,
            adminWorkspaceEntryPreferenceRepository,
            ct
        );

        return result with
        {
            LoadedAdmin = loadedAdmin,
            ScopedRoles = scopedRoles,
            ActiveMenuSlugs = activeMenuSlugs,
            RoleWorkspaceEntryPolicies = rolePolicies,
            AdminWorkspaceEntryPreferences = adminEntryPrefs,
        };
    }
}
