using Core.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using DomainUser = Identity.Domain.Entities.User;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Queries.Menu;

internal static partial class MenuAccessEvaluationLoader
{
    private static readonly HashSet<string> ExcludedPlatformSuperUserCodes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "SUPER_USER",
        "SYSTEM_SUPER_USER",
        "PLATFORM_SUPER_USER",
    };

    private static async Task<(
        DomainUser? LoadedUser,
        IReadOnlyList<RoleEntity> ScopedRoles,
        HashSet<Guid> ExplicitlyHiddenByRole
    )> LoadScopedRolesAndHiddenAsync(
        Guid? userId,
        Guid? effectiveTenantId,
        Guid? claimTenantId,
        bool isSuperUser,
        bool isSystemProtectedUser,
        bool isMembershipContext,
        bool includeScopedRoles,
        IUserRepository? userRepository,
        IRoleMenuItemRepository? roleMenuItemRepository,
        ITenantMembershipRepository? membershipRepository,
        IRoleRepository? roleRepository,
        ITenantHierarchyService? tenantHierarchyService,
        CancellationToken ct
    )
    {
        var explicitlyHiddenByRole = new HashSet<Guid>();
        if (!userId.HasValue)
            return (null, [], explicitlyHiddenByRole);

        var now = DateTime.UtcNow;
        var isPlatformSuperUser =
            !isMembershipContext
            && (isSystemProtectedUser || (isSuperUser && !claimTenantId.HasValue));

        DomainUser? loadedUser = null;
        var scopedRoles = new List<RoleEntity>();
        var roleIdsForMenuVisibility = new HashSet<Guid>();

        if (isMembershipContext && effectiveTenantId.HasValue)
        {
            var memberships = membershipRepository is not null
                ? await membershipRepository.GetActiveForUserAsync(userId.Value, ct)
                : [];
            var membership = memberships?.FirstOrDefault(m =>
                m.MemberTenantId == effectiveTenantId.Value
            );

            if (membership is not null && !string.IsNullOrWhiteSpace(membership.EffectiveRoleCode))
            {
                var roleCode = membership.EffectiveRoleCode.Trim();
                if (
                    !ExcludedPlatformSuperUserCodes.Contains(roleCode)
                    && roleRepository is not null
                )
                {
                    var role = await roleRepository.GetByCodeForTenantOrSystemAsync(
                        roleCode,
                        effectiveTenantId.Value,
                        ct
                    );
                    if (role is not null)
                    {
                        scopedRoles.Add(role);
                        roleIdsForMenuVisibility.Add(role.Id);
                    }
                }
            }
            else if (
                (membership is not null || membershipRepository is null)
                && userRepository is not null
            )
            {
                loadedUser = await LoadUserRoleSummariesAsync(userRepository, userId.Value, ct);
                if (loadedUser is not null)
                {
                    var matchingUserRoles = await FilterActiveUserRolesAsync(
                        loadedUser,
                        effectiveTenantId,
                        now,
                        isInheritedMembership: true,
                        tenantHierarchyService,
                        ct
                    );
                    foreach (var ar in matchingUserRoles)
                    {
                        roleIdsForMenuVisibility.Add(ar.RoleId);
                        if (ar.Role is not null && scopedRoles.All(r => r.Id != ar.Role.Id))
                        {
                            scopedRoles.Add(ar.Role);
                        }
                    }
                }
            }
        }
        else if ((includeScopedRoles || !isPlatformSuperUser) && userRepository is not null)
        {
            loadedUser = await LoadUserRoleSummariesAsync(userRepository, userId.Value, ct);
            if (loadedUser is not null)
            {
                var matchingUserRoles = await FilterActiveUserRolesAsync(
                    loadedUser,
                    effectiveTenantId,
                    now,
                    isInheritedMembership: false,
                    tenantHierarchyService,
                    ct
                );
                foreach (var ar in matchingUserRoles)
                {
                    roleIdsForMenuVisibility.Add(ar.RoleId);
                    if (ar.Role is not null && scopedRoles.All(r => r.Id != ar.Role.Id))
                    {
                        scopedRoles.Add(ar.Role);
                    }
                }
            }
        }

        if (
            !isSuperUser
            && !isSystemProtectedUser
            && roleMenuItemRepository is not null
            && roleIdsForMenuVisibility.Count > 0
        )
        {
            var roleMenuItems =
                (
                    await roleMenuItemRepository.GetByRoleIdsAsync(
                        roleIdsForMenuVisibility.ToList(),
                        ct
                    )
                ) ?? [];
            foreach (var rmi in roleMenuItems)
            {
                if (!rmi.IsVisible)
                {
                    explicitlyHiddenByRole.Add(rmi.MenuItemId);
                }
            }
        }

        return (loadedUser, scopedRoles, explicitlyHiddenByRole);
    }

    private static async Task<IReadOnlyList<UserRole>> FilterActiveUserRolesAsync(
        DomainUser user,
        Guid? effectiveTenantId,
        DateTime now,
        bool isInheritedMembership,
        ITenantHierarchyService? tenantHierarchyService,
        CancellationToken ct
    )
    {
        var matching = new List<UserRole>();
        var ancestorCache = new Dictionary<Guid, bool>();

        foreach (var ar in user.UserRoles)
        {
            if (
                !ar.IsActive
                || ar.IsDeleted
                || (ar.ExpiresAt.HasValue && ar.ExpiresAt <= now)
                || (ar.Role is not null && (ar.Role.IsDeleted || !ar.Role.IsActive))
            )
            {
                continue;
            }

            if (isInheritedMembership)
            {
                if (ar.Role is null || !ExcludedPlatformSuperUserCodes.Contains(ar.Role.Code))
                {
                    matching.Add(ar);
                }

                continue;
            }

            if (!effectiveTenantId.HasValue)
            {
                if (ar.TenantId is null)
                {
                    matching.Add(ar);
                }

                continue;
            }

            if (ar.TenantId is null || ar.TenantId.Value == effectiveTenantId.Value)
            {
                matching.Add(ar);
                continue;
            }

            if (
                ar.InheritToChildren
                && await IsVerifiedAncestorAsync(
                    ar.TenantId.Value,
                    effectiveTenantId.Value,
                    tenantHierarchyService,
                    ancestorCache,
                    ct
                )
            )
            {
                matching.Add(ar);
            }
        }

        return matching;
    }

    private static async Task<bool> IsVerifiedAncestorAsync(
        Guid candidateAncestorTenantId,
        Guid targetTenantId,
        ITenantHierarchyService? tenantHierarchyService,
        Dictionary<Guid, bool> ancestorCache,
        CancellationToken ct
    )
    {
        if (tenantHierarchyService is null)
        {
            return false;
        }

        if (ancestorCache.TryGetValue(candidateAncestorTenantId, out var isAncestor))
        {
            return isAncestor;
        }

        isAncestor = await tenantHierarchyService.IsDescendantOrSameAsync(
            candidateAncestorTenantId,
            targetTenantId,
            ct
        );
        ancestorCache[candidateAncestorTenantId] = isAncestor;
        return isAncestor;
    }

    private static async Task<DomainUser?> LoadUserRoleSummariesAsync(
        IUserRepository userRepository,
        Guid userId,
        CancellationToken ct
    )
    {
        var lookup = await userRepository.GetActiveRoleSummariesAsync(userId, ct);
        return lookup.Handled ? lookup.User : await userRepository.GetWithRolesAsync(userId, ct);
    }
}
