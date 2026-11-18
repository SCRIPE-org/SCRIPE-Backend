using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Chunk-level role and user-group assignability preloading for <see cref="AdminDataExchangeProvider"/>.
/// Pre-evaluates <c>SYSTEM_SUPER_ADMIN</c> exclusivity, tenant scope, and caller priority/permission bounds once per chunk.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
    private sealed record PreloadedChunkAssignability(
        IReadOnlyDictionary<Guid, string> RoleErrorsById,
        IReadOnlyDictionary<Guid, string> GroupErrorsById
    );

    private async Task<PreloadedChunkAssignability> PreloadChunkAssignabilityAsync(
        ICurrentUser actorProxy,
        IReadOnlyDictionary<string, Role> rolesByCode,
        IReadOnlyDictionary<string, UserGroup> groupsByCode,
        DataExchangeExecutionContext context
    )
    {
        var roleErrors = new Dictionary<Guid, string>();
        var groupErrors = new Dictionary<Guid, string>();

        var distinctRoles = rolesByCode.Values
            .Concat(
                groupsByCode.Values
                    .SelectMany(g => g.UserGroupRoles)
                    .Where(ugr => !ugr.IsDeleted && ugr.IsActive && ugr.Role is not null && !ugr.Role.IsDeleted)
                    .Select(ugr => ugr.Role)
            )
            .DistinctBy(r => r.Id)
            .ToList();

        if (distinctRoles.Count == 0 && groupsByCode.Count == 0)
            return new PreloadedChunkAssignability(roleErrors, groupErrors);

        var bypassPrivilegeCheck = actorProxy.IsSystemProtectedAdmin;
        var assignerBestPriority = int.MaxValue;
        var currentPermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!bypassPrivilegeCheck && distinctRoles.Count > 0 && actorProxy.Id.HasValue)
        {
            var now = DateTime.UtcNow;
            var ambient = DataExchangeAmbientContext.Current;
            var isMembershipContext =
                actorProxy.IsMembershipContext
                || (ambient is { UserId: var ambUserId } && ambUserId == actorProxy.Id.Value && ambient.IsMembershipContext);

            if (isMembershipContext)
            {
                var membership = await db.TenantMemberships
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(m =>
                        !m.IsDeleted
                        && m.IsActive
                        && m.AdminId == actorProxy.Id.Value
                        && m.MemberTenantId == context.TenantId
                        && (!m.ExpiresAt.HasValue || m.ExpiresAt > now)
                    )
                    .Select(m => new { m.EffectiveRoleCode })
                    .FirstOrDefaultAsync(context.CancellationToken);

                if (membership is not null)
                {
                    if (!string.IsNullOrWhiteSpace(membership.EffectiveRoleCode))
                    {
                        var effectiveCode = membership.EffectiveRoleCode.Trim();
                        if (!IsExcludedPlatformRoleCode(effectiveCode))
                        {
                            var effectiveRole = await db.Roles
                                .IgnoreQueryFilters()
                                .AsNoTracking()
                                .Include(r => r.RolePermissions)
                                .ThenInclude(rp => rp.Permission)
                                .Where(r =>
                                    !r.IsDeleted
                                    && r.IsActive
                                    && r.Code == effectiveCode
                                    && (r.TenantId == context.TenantId || (r.TenantId == null && r.IsSystem))
                                )
                                .OrderBy(r => r.TenantId == context.TenantId ? 0 : 1)
                                .FirstOrDefaultAsync(context.CancellationToken);

                            if (effectiveRole is not null)
                            {
                                assignerBestPriority = effectiveRole.Priority;
                                currentPermissions = effectiveRole.RolePermissions
                                    .Where(rp => !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted && rp.Permission.IsActive && !rp.Permission.PlatformOnly)
                                    .Select(rp => rp.Permission.PermissionCode)
                                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                            }
                        }
                    }
                    else
                    {
                        var scopedRoleCodes = actorProxy.Roles
                            .Where(code => !string.IsNullOrWhiteSpace(code) && !IsExcludedPlatformRoleCode(code.Trim()))
                            .Select(code => code.Trim())
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList();

                        if (scopedRoleCodes.Count > 0)
                        {
                            var scopedRoles = await db.Roles
                                .IgnoreQueryFilters()
                                .AsNoTracking()
                                .Include(r => r.RolePermissions)
                                .ThenInclude(rp => rp.Permission)
                                .Where(r =>
                                    !r.IsDeleted
                                    && r.IsActive
                                    && scopedRoleCodes.Contains(r.Code)
                                    && (r.TenantId == context.TenantId || (r.TenantId == null && r.IsSystem))
                                )
                                .ToListAsync(context.CancellationToken);

                            if (scopedRoles.Count > 0)
                            {
                                assignerBestPriority = scopedRoles.Min(r => r.Priority);
                                currentPermissions = scopedRoles
                                    .SelectMany(r => r.RolePermissions
                                        .Where(rp => !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted && rp.Permission.IsActive && !rp.Permission.PlatformOnly)
                                        .Select(rp => rp.Permission.PermissionCode))
                                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
                            }
                        }
                    }
                }
            }
            else
            {
                var callerAdmin = await adminRepository.GetWithRolesAsync(actorProxy.Id.Value, context.CancellationToken);
                callerAdmin ??= await db.Admins
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Include(a => a.AdminRoles)
                    .ThenInclude(ar => ar.Role)
                    .ThenInclude(r => r.RolePermissions)
                    .ThenInclude(rp => rp.Permission)
                    .FirstOrDefaultAsync(a => !a.IsDeleted && a.Id == actorProxy.Id.Value, context.CancellationToken);

                var activeAssignments = callerAdmin?.AdminRoles
                    .Where(ar =>
                        ar.IsActive
                        && !ar.IsDeleted
                        && ar.Role is not null
                        && !ar.Role.IsDeleted
                        && ar.Role.IsActive
                        && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                        && (!ar.TenantId.HasValue || ar.TenantId == context.TenantId || ar.InheritToChildren)
                    )
                    .ToList() ?? [];

                assignerBestPriority = activeAssignments
                    .Select(ar => ar.Role.Priority)
                    .DefaultIfEmpty(int.MaxValue)
                    .Min();

                currentPermissions = activeAssignments
                    .SelectMany(ar => ar.Role.RolePermissions
                        .Where(rp => !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted)
                        .Select(rp => rp.Permission.PermissionCode))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            var actorPermissions = actorProxy.Permissions
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (actorPermissions.Count > 0)
                currentPermissions.IntersectWith(actorPermissions);
            else if (isMembershipContext && ambient is { UserId: var uid, EffectivePermissions: { } effectivePerms } && uid == actorProxy.Id.Value && effectivePerms.Count == 0)
                currentPermissions.Clear();
        }

        foreach (var role in distinctRoles)
        {
            if (string.Equals(role.Code, "SYSTEM_SUPER_ADMIN", StringComparison.OrdinalIgnoreCase))
            {
                roleErrors[role.Id] = NonEmptyLocalized(localizer["role.protectedRoleExclusive"], "SYSTEM_SUPER_ADMIN cannot be assigned via Data Exchange.");
                continue;
            }

            if (role.TenantId.HasValue && role.TenantId != context.TenantId)
            {
                roleErrors[role.Id] = NonEmptyLocalized(localizer["role.fallbackMustBeSameTenant"], "Role belongs to another tenant.");
                continue;
            }

            if (bypassPrivilegeCheck)
                continue;

            if (role.Priority <= assignerBestPriority)
            {
                roleErrors[role.Id] = NonEmptyLocalized(
                    localizer["role.insufficientPriority", new { priority = role.Priority, minPriority = assignerBestPriority }],
                    $"Role '{role.Code}' exceeds or equals caller privilege priority."
                );
                continue;
            }

            IEnumerable<string> rolePerms = role.RolePermissions
                .Where(rp => !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted)
                .Select(rp => rp.Permission.PermissionCode)
                .ToList();

            if (!rolePerms.Any())
            {
                var hydrated = await roleRepository.GetWithPermissionsAsync(role.Id, context.CancellationToken);
                if (hydrated is not null)
                    rolePerms = hydrated.RolePermissions.Select(rp => rp.Permission.PermissionCode);
            }

            foreach (var permission in rolePerms)
            {
                if (!currentPermissions.Contains(permission))
                {
                    roleErrors[role.Id] = NonEmptyLocalized(
                        localizer["role.permissionEscalation", new { permission }],
                        $"Role '{role.Code}' grants permission '{permission}' not held by caller."
                    );
                    break;
                }
            }
        }

        foreach (var group in groupsByCode.Values)
        {
            if (group.TenantId.HasValue && group.TenantId != context.TenantId)
            {
                groupErrors[group.Id] = NonEmptyLocalized(localizer["role.fallbackMustBeSameTenant"], "User group belongs to another tenant.");
                continue;
            }

            var groupRoles = group.UserGroupRoles
                .Where(ugr => !ugr.IsDeleted && ugr.IsActive && ugr.Role is not null && !ugr.Role.IsDeleted)
                .Select(ugr => ugr.Role)
                .DistinctBy(r => r.Id);

            foreach (var groupRole in groupRoles)
            {
                if (roleErrors.TryGetValue(groupRole.Id, out var roleErr))
                {
                    groupErrors[group.Id] = roleErr;
                    break;
                }
            }
        }

        return new PreloadedChunkAssignability(roleErrors, groupErrors);
    }

    private static bool IsExcludedPlatformRoleCode(string roleCode) =>
        string.Equals(roleCode, "SUPER_ADMIN", StringComparison.OrdinalIgnoreCase)
        || string.Equals(roleCode, "SYSTEM_SUPER_ADMIN", StringComparison.OrdinalIgnoreCase)
        || string.Equals(roleCode, "PLATFORM_SUPER_ADMIN", StringComparison.OrdinalIgnoreCase);

    private static string NonEmptyLocalized(string? candidate, string fallback) =>
        string.IsNullOrWhiteSpace(candidate) ? fallback : candidate;
}
