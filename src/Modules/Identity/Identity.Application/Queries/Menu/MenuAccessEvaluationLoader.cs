using Core.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Shared data loader that gathers workspace, menu item, role-menu visibility,
/// scoped active roles, and platform-only permission metadata and invokes <see cref="IMenuAccessEvaluator"/>.
/// </summary>
internal static partial class MenuAccessEvaluationLoader
{
    public static async Task<MenuAccessEvaluationResult> LoadAndEvaluateAsync(
        Guid? userId,
        Guid? effectiveTenantId,
        Guid? claimTenantId,
        bool isSuperUser,
        bool isSystemProtectedUser,
        IEnumerable<string> permissions,
        IMenuItemRepository menuItemRepository,
        IWorkspaceRepository workspaceRepository,
        IFeatureChecker featureChecker,
        IRoleMenuItemRepository? roleMenuItemRepository,
        IUserRepository? userRepository,
        IUserPermissionCache? permissionCache,
        IMenuAccessEvaluator? evaluator,
        CancellationToken ct,
        bool isMembershipContext = false,
        ITenantMembershipRepository? membershipRepository = null,
        IRoleRepository? roleRepository = null,
        bool includeScopedRoles = false,
        ITenantHierarchyService? tenantHierarchyService = null,
        IRoleWorkspaceEntryPolicyRepository? roleWorkspaceEntryPolicyRepository = null,
        IUserWorkspaceEntryPreferenceRepository? userWorkspaceEntryPreferenceRepository = null
    )
    {
        var userPermissions = (permissions ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var platformOnlyPermissions =
            (
                permissionCache is not null
                    ? await permissionCache.GetPlatformOnlyPermissionCodesAsync(ct)
                    : null
            ) ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var enabledWorkspaces = (await workspaceRepository.GetAllEnabledAsync(ct)) ?? [];
        var activeMenuItems = (await menuItemRepository.GetAllActiveAsync(ct)) ?? [];

        var (loadedUser, scopedRoles, explicitlyHiddenByRole) =
            await LoadScopedRolesAndHiddenAsync(
                userId,
                effectiveTenantId,
                claimTenantId,
                isSuperUser,
                isSystemProtectedUser,
                isMembershipContext,
                includeScopedRoles,
                userRepository,
                roleMenuItemRepository,
                membershipRepository,
                roleRepository,
                tenantHierarchyService,
                ct
            );

        var context = new MenuAccessEvaluationContext(
            UserId: userId,
            EffectiveTenantId: effectiveTenantId,
            ClaimTenantId: claimTenantId,
            IsSuperUser: isSuperUser,
            IsSystemProtectedUser: isSystemProtectedUser,
            EnabledWorkspaces: enabledWorkspaces,
            ActiveMenuItems: activeMenuItems,
            UserPermissions: userPermissions,
            PlatformOnlyPermissions: platformOnlyPermissions,
            ExplicitlyHiddenByRole: explicitlyHiddenByRole,
            FeatureChecker: featureChecker
        );

        var activeEvaluator = evaluator ?? new MenuAccessEvaluator();
        var result = await activeEvaluator.EvaluateAsync(context, ct);
        var activeMenuSlugs = activeMenuItems
            .Where(m => !string.IsNullOrWhiteSpace(m.Slug))
            .Select(m => m.Slug)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var (rolePolicies, userEntryPrefs) = await LoadWorkspaceEntryRulesAsync(
            userId,
            effectiveTenantId,
            scopedRoles,
            roleWorkspaceEntryPolicyRepository,
            userWorkspaceEntryPreferenceRepository,
            ct
        );

        return result with
        {
            LoadedUser = loadedUser,
            ScopedRoles = scopedRoles,
            ActiveMenuSlugs = activeMenuSlugs,
            RoleWorkspaceEntryPolicies = rolePolicies,
            UserWorkspaceEntryPreferences = userEntryPrefs,
        };
    }
}
