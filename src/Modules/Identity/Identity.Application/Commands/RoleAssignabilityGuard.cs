using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
// Identity.Application.Commands.Role (the CreateRoleCommandHandler folder/namespace) is a
// sibling namespace of this file's own -- from inside Identity.Application.Commands, a bare
// `Role` token resolves to that namespace, not the entity type, so an explicit alias is needed
// anywhere this file names the type directly (as opposed to `var`-inferring it).
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Commands;

/// <summary>
/// Shared guard for every path that links a Role (directly or via a UserGroup) to an admin
/// without going through the fully-vetted AssignRoleToAdminCommandHandler: UserGroup
/// Create/CreateCurrentTenantUserGroup/Update/SetGroupRoles, and CreateAdminCommandHandler's own inline
/// RoleIds/UserGroupIds. None of these validate the ids they're given on their own -- and any
/// admin linked (directly, or via group membership) to a role gets that role's full permission
/// set (see Identity.Infrastructure AdminRepository's AdminRoles/GroupRoles projections) -- so
/// this must run before every one of those writes.
/// </summary>
public static partial class RoleAssignabilityGuard
{
    /// <summary>
    /// Validates role IDs for existence, tenant compatibility, SYSTEM_SUPER_ADMIN exclusivity, and caller privilege bounds.
    /// </summary>
    public static async Task<Result> ValidateRoleIdsAsync(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IReadOnlyCollection<Guid> roleIds,
        Guid? targetTenantId,
        ILocalizer l,
        CancellationToken ct
    )
    {
        if (roleIds.Count == 0)
            return Result.Success();

        var distinctRoleIds = roleIds.Distinct().ToList();
        var roles = await roleRepository.GetByIdsAsync(distinctRoleIds, ct);
        if (roles.Count != distinctRoleIds.Count)
            return Error.NotFound(ErrorCodes.NotFound, l.NotFound("role"));

        foreach (var role in roles)
        {
            // SYSTEM_SUPER_ADMIN is exclusive to the protected system admin (see
            // AssignRoleToAdminCommandHandler) -- never assignable through group membership or
            // direct creation.
            if (role.Code == "SYSTEM_SUPER_ADMIN")
                return Error.Forbidden(ErrorCodes.Forbidden, l["role.protectedRoleExclusive"]);

            // Tenant-specific roles can only be linked within their own tenant; global roles
            // (TenantId = null) can be linked under any tenant.
            if (role.TenantId.HasValue && role.TenantId != targetTenantId)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    l["role.fallbackMustBeSameTenant"]
                );
        }

        return await ValidateAgainstCallerPrivilegeAsync(
            roleRepository,
            adminRepository,
            currentUser,
            roles,
            l,
            ct
        );
    }

    /// <summary>
    /// Validates user group IDs for existence, tenant compatibility, and privilege bounds of linked roles.
    /// </summary>
    public static async Task<Result> ValidateUserGroupIdsAsync(
        IUserGroupRepository userGroupRepository,
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IReadOnlyCollection<Guid> groupIds,
        Guid? targetTenantId,
        ILocalizer l,
        CancellationToken ct
    )
    {
        if (groupIds.Count == 0)
            return Result.Success();

        var groupRoles = new List<RoleEntity>();
        foreach (var groupId in groupIds.Distinct())
        {
            // *WithDetails* -- roles (with permissions) must be loaded so the escalation check
            // below can see what this group actually grants a new member, not just its own
            // existence/tenant.
            var group = await userGroupRepository.GetByIdWithDetailsAsync(groupId, ct);
            if (group == null)
                return Error.NotFound(ErrorCodes.NotFound, l.NotFound("userGroup"));

            // Tenant-specific groups can only be linked within their own tenant; global groups
            // (TenantId = null) can be linked under any tenant.
            if (group.TenantId.HasValue && group.TenantId != targetTenantId)
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    l["role.fallbackMustBeSameTenant"]
                );

            groupRoles.AddRange(group.UserGroupRoles.Select(ugr => ugr.Role));
        }

        // SECURITY: privilege escalation prevention. A group's linked roles grant their full
        // permission set to every member (AdminRepository's GroupRoles projection) -- without
        // this, a caller holding only admins.create (not the dedicated admins.assign_roles
        // that gates direct assignment) could attach a brand-new admin straight to a
        // pre-existing, more-privileged group and have it inherit those roles' permissions
        // indirectly, bypassing the same boundary ValidateRoleIdsAsync enforces for direct
        // role ids.
        return await ValidateAgainstCallerPrivilegeAsync(
            roleRepository,
            adminRepository,
            currentUser,
            groupRoles.DistinctBy(r => r.Id).ToList(),
            l,
            ct
        );
    }

    /// <summary>
    /// The identical check AssignRoleToAdminCommandHandler already applies when assigning a
    /// role directly to an existing admin: the caller can't link a role of equal-or-higher
    /// priority than their own best active role, nor a role granting a permission they don't
    /// already hold. System Protected Admin bypasses this, exactly like the vetted handler.
    /// Shared by both id-list checks above since a role reached via group membership grants the
    /// identical effective permissions as one assigned directly. Public so any OTHER path that
    /// links roles to an admin outside the two id-list shapes above (e.g. a bulk "nuke &amp; pave"
    /// sync that already resolved its own SYSTEM_SUPER_ADMIN/tenant-compatibility checks and
    /// only needs the priority/permission-subset half) can reuse this exact vetted logic
    /// instead of growing its own drifted copy.
    /// </summary>
    public static async Task<Result> ValidateAgainstCallerPrivilegeAsync(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IReadOnlyCollection<RoleEntity> roles,
        ILocalizer l,
        CancellationToken ct
    )
    {
        if (roles.Count == 0 || AccountScopePolicyHelper.IsSystemProtectedAdmin(currentUser))
            return Result.Success();

        var now = DateTime.UtcNow;
        int assignerBestPriority;
        HashSet<string> currentPermissions;

        if (currentUser.IsMembershipContext)
        {
            var scopedRoles = await RolePriorityPolicyHelper.ResolveMembershipScopedRolesAsync(
                currentUser,
                roleRepository,
                ct
            );
            assignerBestPriority = scopedRoles
                .Select(static r => r.Priority)
                .DefaultIfEmpty(int.MaxValue)
                .Min();

            var membershipPermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var scopedRole in scopedRoles)
            {
                var hydrated = await roleRepository.GetWithPermissionsAsync(scopedRole.Id, ct)
                    ?? scopedRole;
                foreach (var rp in hydrated.RolePermissions)
                {
                    if (
                        !rp.IsDeleted
                        && rp.Permission
                            is { IsDeleted: false, IsActive: true, PlatformOnly: false }
                    )
                    {
                        membershipPermissions.Add(rp.Permission.PermissionCode);
                    }
                }
            }

            var actorPermissions = currentUser
                .Permissions.Where(static p => !string.IsNullOrWhiteSpace(p))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            membershipPermissions.IntersectWith(actorPermissions);
            currentPermissions = membershipPermissions;
        }
        else
        {
            var callerAdminId = currentUser.Id;
            var currentAdminWithRoles = callerAdminId.HasValue
                ? await adminRepository.GetWithRolesAsync(callerAdminId.Value, ct)
                : null;

            // Priority-based check: Can't link roles with equal or higher priority than the
            // caller's own best (lowest-number) active role priority within the active tenant scope.
            // Lower Priority number = higher privilege (0 is highest)
            var activeTenantId = currentUser.EffectiveTenantId ?? currentUser.TenantId;
            var activeAssignments = currentAdminWithRoles is not null
                ? RolePriorityPolicyHelper
                    .FilterScopedActiveAdminRoles(
                        currentAdminWithRoles,
                        now,
                        activeTenantId,
                        isSystemProtectedAdmin: false
                    )
                    .ToList()
                : [];

            assignerBestPriority = activeAssignments
                .Select(static ar => ar.Role!.Priority)
                .DefaultIfEmpty(int.MaxValue)
                .Min();

            // Permission-based check: Can't link a role granting a permission the caller
            // doesn't already hold.
            currentPermissions = activeAssignments
                .SelectMany(static ar =>
                    ar.Role!.RolePermissions.Where(static rp =>
                            !rp.IsDeleted && rp.Permission is { IsDeleted: false }
                        )
                        .Select(static rp => rp.Permission!.PermissionCode)
                )
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (currentUser.IsPersonalAccessToken)
            {
                var patPermissions = currentUser
                    .Permissions.Where(static p => !string.IsNullOrWhiteSpace(p))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                currentPermissions.IntersectWith(patPermissions);
            }
        }

        foreach (var role in roles)
        {
            if (role.Priority <= assignerBestPriority)
            {
                return Error.Forbidden(
                    ErrorCodes.RoleInsufficientPriority,
                    l[
                        "role.insufficientPriority",
                        new { priority = role.Priority, minPriority = assignerBestPriority }
                    ]
                );
            }

            var roleWithPermissions = await roleRepository.GetWithPermissionsAsync(role.Id, ct);
            var rolePermissions = roleWithPermissions
                ?.RolePermissions.Where(rp =>
                    !rp.IsDeleted && rp.Permission is { IsDeleted: false }
                )
                .ToList()
                ?? [];

            foreach (var rp in rolePermissions)
            {
                var permission = rp.Permission!.PermissionCode;
                if (!currentPermissions.Contains(permission))
                {
                    return Error.Forbidden(
                        ErrorCodes.PermissionEscalation,
                        l["role.permissionEscalation", new { permission }]
                    );
                }

                var scopeBoundsResult = ValidateRolePermissionScopeBounds(
                    currentUser,
                    rp,
                    permission,
                    l
                );
                if (scopeBoundsResult.IsFailure)
                {
                    return scopeBoundsResult;
                }
            }
        }

        return Result.Success();
    }
}
