using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands;

/// <summary>
/// Shared guard for every path that links a Role (directly or via a UserGroup) to an admin
/// without going through the fully-vetted AssignRoleToAdminCommandHandler: UserGroup
/// Create/CreateForMyTenant/Update/SetGroupRoles, and CreateAdminCommandHandler's own inline
/// RoleIds/UserGroupIds. None of these validate the ids they're given on their own -- and any
/// admin linked (directly, or via group membership) to a role gets that role's full permission
/// set (see Identity.Infrastructure AdminRepository's AdminRoles/GroupRoles projections) -- so
/// this must run before every one of those writes.
/// </summary>
public static class RoleAssignabilityGuard
{
    public static async Task<Result> ValidateRoleIdsAsync(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IReadOnlyCollection<Guid> roleIds,
        Guid? targetTenantId,
        ILocalizer l,
        CancellationToken ct)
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
                return Error.Validation(ErrorCodes.ValidationFailed, l["role.fallbackMustBeSameTenant"]);
        }

        // SECURITY: Privilege escalation prevention -- the identical check
        // AssignRoleToAdminCommandHandler already applies when assigning a role directly to an
        // existing admin. Without this, a caller holding only the ordinary create/update
        // permission for this resource (e.g. user_groups.update) -- and NOT the dedicated
        // admins.assign_roles permission that gates the vetted direct-assignment path -- could
        // link a role of ANY priority/permission set through a group (or directly at
        // admin-creation time), then add an admin to that group, fully bypassing the escalation
        // boundary the dedicated permission was designed to enforce. System Protected Admin
        // bypasses this check, exactly like the vetted handler.
        if (!currentUser.IsSystemProtectedAdmin)
        {
            var callerAdminId = currentUser.Id;
            var currentAdminWithRoles = callerAdminId.HasValue
                ? await adminRepository.GetWithRolesAsync(callerAdminId.Value, ct)
                : null;

            // Priority-based check: Can't link roles with equal or higher priority than the
            // caller's own best (lowest-number) active role priority.
            // Lower Priority number = higher privilege (0 is highest)
            var assignerBestPriority =
                currentAdminWithRoles
                    ?.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                    .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                    .Select(ar => ar.Role.Priority)
                    .DefaultIfEmpty(int.MaxValue)
                    .Min() ?? int.MaxValue;

            // Permission-based check: Can't link a role granting a permission the caller
            // doesn't already hold.
            var currentPermissions =
                currentAdminWithRoles
                    ?.AdminRoles.Where(ar => ar.IsActive)
                    .SelectMany(ar =>
                        ar.Role.RolePermissions.Select(rp => rp.Permission.PermissionCode)
                    )
                    .ToHashSet() ?? [];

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
                var rolePermissions =
                    roleWithPermissions?.RolePermissions.Select(rp => rp.Permission.PermissionCode)
                    ?? [];

                foreach (var permission in rolePermissions)
                {
                    if (!currentPermissions.Contains(permission))
                    {
                        return Error.Forbidden(
                            ErrorCodes.PermissionEscalation,
                            l["role.permissionEscalation", new { permission }]
                        );
                    }
                }
            }
        }

        return Result.Success();
    }

    public static async Task<Result> ValidateUserGroupIdsAsync(
        IUserGroupRepository userGroupRepository,
        IReadOnlyCollection<Guid> groupIds,
        Guid? targetTenantId,
        ILocalizer l,
        CancellationToken ct)
    {
        if (groupIds.Count == 0)
            return Result.Success();

        foreach (var groupId in groupIds.Distinct())
        {
            var group = await userGroupRepository.GetByIdAsync(groupId, ct);
            if (group == null)
                return Error.NotFound(ErrorCodes.NotFound, l.NotFound("userGroup"));

            // Tenant-specific groups can only be linked within their own tenant; global groups
            // (TenantId = null) can be linked under any tenant.
            if (group.TenantId.HasValue && group.TenantId != targetTenantId)
                return Error.Validation(ErrorCodes.ValidationFailed, l["role.fallbackMustBeSameTenant"]);
        }

        return Result.Success();
    }
}
