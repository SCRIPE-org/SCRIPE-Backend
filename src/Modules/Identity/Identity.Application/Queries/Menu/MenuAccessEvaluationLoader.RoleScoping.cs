using Core.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using AdminEntity = Identity.Domain.Entities.Admin;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Queries.Menu;

internal static partial class MenuAccessEvaluationLoader
{
    private static readonly HashSet<string> ExcludedPlatformSuperAdminCodes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "SUPER_ADMIN",
        "SYSTEM_SUPER_ADMIN",
        "PLATFORM_SUPER_ADMIN",
    };

    private static async Task<(
        AdminEntity? LoadedAdmin,
        IReadOnlyList<RoleEntity> ScopedRoles,
        HashSet<Guid> ExplicitlyHiddenByRole
    )> LoadScopedRolesAndHiddenAsync(
        Guid? adminId,
        Guid? effectiveTenantId,
        Guid? claimTenantId,
        bool isSuperAdmin,
        bool isSystemProtectedAdmin,
        bool isMembershipContext,
        bool includeScopedRoles,
        IAdminRepository? adminRepository,
        IRoleMenuItemRepository? roleMenuItemRepository,
        ITenantMembershipRepository? membershipRepository,
        IRoleRepository? roleRepository,
        ITenantHierarchyService? tenantHierarchyService,
        CancellationToken ct
    )
    {
        var explicitlyHiddenByRole = new HashSet<Guid>();
        if (!adminId.HasValue)
            return (null, [], explicitlyHiddenByRole);

        var now = DateTime.UtcNow;
        var isPlatformSuperAdmin =
            !isMembershipContext
            && (isSystemProtectedAdmin || (isSuperAdmin && !claimTenantId.HasValue));

        AdminEntity? loadedAdmin = null;
        var scopedRoles = new List<RoleEntity>();
        var roleIdsForMenuVisibility = new HashSet<Guid>();

        if (isMembershipContext && effectiveTenantId.HasValue)
        {
            var memberships = membershipRepository is not null
                ? await membershipRepository.GetActiveForAdminAsync(adminId.Value, ct)
                : [];
            var membership = memberships?.FirstOrDefault(m =>
                m.MemberTenantId == effectiveTenantId.Value
            );

            if (membership is not null && !string.IsNullOrWhiteSpace(membership.EffectiveRoleCode))
            {
                var roleCode = membership.EffectiveRoleCode.Trim();
                if (
                    !ExcludedPlatformSuperAdminCodes.Contains(roleCode)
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
                && adminRepository is not null
            )
            {
                loadedAdmin = await LoadAdminRoleSummariesAsync(adminRepository, adminId.Value, ct);
                if (loadedAdmin is not null)
                {
                    var matchingAdminRoles = await FilterActiveAdminRolesAsync(
                        loadedAdmin,
                        effectiveTenantId,
                        now,
                        isInheritedMembership: true,
                        tenantHierarchyService,
                        ct
                    );
                    foreach (var ar in matchingAdminRoles)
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
        else if ((includeScopedRoles || !isPlatformSuperAdmin) && adminRepository is not null)
        {
            loadedAdmin = await LoadAdminRoleSummariesAsync(adminRepository, adminId.Value, ct);
            if (loadedAdmin is not null)
            {
                var matchingAdminRoles = await FilterActiveAdminRolesAsync(
                    loadedAdmin,
                    effectiveTenantId,
                    now,
                    isInheritedMembership: false,
                    tenantHierarchyService,
                    ct
                );
                foreach (var ar in matchingAdminRoles)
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
            !isSuperAdmin
            && !isSystemProtectedAdmin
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

        return (loadedAdmin, scopedRoles, explicitlyHiddenByRole);
    }

    private static async Task<IReadOnlyList<AdminRole>> FilterActiveAdminRolesAsync(
        AdminEntity admin,
        Guid? effectiveTenantId,
        DateTime now,
        bool isInheritedMembership,
        ITenantHierarchyService? tenantHierarchyService,
        CancellationToken ct
    )
    {
        var matching = new List<AdminRole>();
        var ancestorCache = new Dictionary<Guid, bool>();

        foreach (var ar in admin.AdminRoles)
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
                if (ar.Role is null || !ExcludedPlatformSuperAdminCodes.Contains(ar.Role.Code))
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

    private static async Task<AdminEntity?> LoadAdminRoleSummariesAsync(
        IAdminRepository adminRepository,
        Guid adminId,
        CancellationToken ct
    )
    {
        var lookup = await adminRepository.GetActiveRoleSummariesAsync(adminId, ct);
        return lookup.Handled ? lookup.Admin : await adminRepository.GetWithRolesAsync(adminId, ct);
    }
}
