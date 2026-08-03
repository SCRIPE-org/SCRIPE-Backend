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
