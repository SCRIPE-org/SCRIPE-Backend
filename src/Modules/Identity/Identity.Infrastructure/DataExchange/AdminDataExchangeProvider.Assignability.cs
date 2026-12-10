using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Identity.Domain.Entities;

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

        var distinctRoles = rolesByCode
            .Values.Concat(
                groupsByCode
                    .Values.SelectMany(g => g.UserGroupRoles)
                    .Where(ugr =>
                        !ugr.IsDeleted
                        && ugr.IsActive
                        && ugr.Role is not null
                        && !ugr.Role.IsDeleted
                    )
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
            (assignerBestPriority, currentPermissions) = await ResolveCallerPrivilegeBoundsAsync(
                actorProxy,
                actorProxy.Id.Value,
                context
            );
        }

        foreach (var role in distinctRoles)
        {
            if (string.Equals(role.Code, "SYSTEM_SUPER_ADMIN", StringComparison.OrdinalIgnoreCase))
            {
                roleErrors[role.Id] = NonEmptyLocalized(
                    localizer["role.protectedRoleExclusive"],
                    "SYSTEM_SUPER_ADMIN cannot be assigned via Data Exchange."
                );
                continue;
            }

            if (role.TenantId.HasValue && role.TenantId != context.TenantId)
            {
                roleErrors[role.Id] = NonEmptyLocalized(
                    localizer["role.fallbackMustBeSameTenant"],
                    "Role belongs to another tenant."
                );
                continue;
            }

            if (bypassPrivilegeCheck)
                continue;

            if (role.Priority <= assignerBestPriority)
            {
                roleErrors[role.Id] = NonEmptyLocalized(
                    localizer[
                        "role.insufficientPriority",
                        new { priority = role.Priority, minPriority = assignerBestPriority }
                    ],
                    $"Role '{role.Code}' exceeds or equals caller privilege priority."
                );
                continue;
            }

            var rolePerms = role
                .RolePermissions.Where(rp =>
                    !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted
                )
                .ToList();

            if (rolePerms.Count == 0)
            {
                var hydrated = await roleRepository.GetWithPermissionsAsync(
                    role.Id,
                    context.CancellationToken
                );
                if (hydrated is not null)
                    rolePerms = hydrated
                        .RolePermissions.Where(rp =>
                            !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted
                        )
                        .ToList();
            }

            foreach (var rp in rolePerms)
            {
                var permission = rp.Permission!.PermissionCode;
                if (!currentPermissions.Contains(permission))
                {
                    roleErrors[role.Id] = NonEmptyLocalized(
                        localizer["role.permissionEscalation", new { permission }],
                        $"Role '{role.Code}' grants permission '{permission}' not held by caller."
                    );
                    break;
                }

                if (
                    !actorProxy.IsSuperAdmin
                    && !string.IsNullOrWhiteSpace(rp.RecordScope)
                    && Core.Application.Authorization.RecordScopeNames.TryParse(
                        rp.RecordScope,
                        out var roleRecordScope
                    )
                    && roleRecordScope != Core.Application.Authorization.RecordScopeKind.None
                )
                {
                    if (
                        !actorProxy.PermissionRecordScopes.TryGetValue(
                            permission,
                            out var callerRecordScopeRaw
                        )
                        || !Core.Application.Authorization.RecordScopeNames.TryParse(
                            callerRecordScopeRaw,
                            out var callerRecordScope
                        )
                        || !Core.Application.Authorization.BoundGrantEvaluator.ScopeDominates(
                            callerRecordScope,
                            roleRecordScope
                        )
                    )
                    {
                        roleErrors[role.Id] = NonEmptyLocalized(
                            localizer["role.permissionEscalation", new { permission }],
                            $"Role '{role.Code}' record scope exceeds caller ceiling on '{permission}'."
                        );
                        break;
                    }
                }
            }
        }

        foreach (var group in groupsByCode.Values)
        {
            if (group.TenantId.HasValue && group.TenantId != context.TenantId)
            {
                groupErrors[group.Id] = NonEmptyLocalized(
                    localizer["role.fallbackMustBeSameTenant"],
                    "User group belongs to another tenant."
                );
                continue;
            }

            var groupRoles = group
                .UserGroupRoles.Where(ugr =>
                    !ugr.IsDeleted && ugr.IsActive && ugr.Role is not null && !ugr.Role.IsDeleted
                )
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
