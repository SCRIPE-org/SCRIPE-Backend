using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Partial implementation of <see cref="AssignPermissionsToRoleCommandHandler"/>.
/// </summary>
public sealed partial class AssignPermissionsToRoleCommandHandler
{
    /// <summary>
    /// Parses incoming permission IDs and enforces escalation, platform-only, tenant-entitlement, and required-field guards.
    /// </summary>
    private async Task<
        Result<(
            List<(Guid PermissionId, string? Scope, List<string>? Restrictions)> Assignments,
            HashSet<string> PermissionCodes
        )>
    > ParseAndValidateAssignmentsAsync(
        Identity.Domain.Entities.Role role,
        AssignPermissionsToRoleCommand request,
        CancellationToken ct
    )
    {
        // 2. Parse and validate new assignments
        var userPermissionCodes = _currentUser.Permissions.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );

        var requestedAssignments =
            new List<(Guid PermissionId, string? Scope, List<string>? Restrictions)>();
        var seenPermissionIds = new HashSet<Guid>();

        foreach (var assignment in request.Permissions)
        {
            var permissionId = Guid.TryParse(assignment.PermissionId, out var directPermId)
                ? directPermId
                : _idEncryption.TryDecrypt(assignment.PermissionId);

            if (!permissionId.HasValue)
                continue;

            if (!seenPermissionIds.Add(permissionId.Value))
                continue;

            requestedAssignments.Add(
                (
                    permissionId.Value,
                    assignment.ScopeOverride,
                    assignment.RestrictedFields?.ToList()
                )
            );
        }

        var permissionsById = (
            await _permissionRepository.GetByIdsAsync(seenPermissionIds, ct)
        ).ToDictionary(permission => permission.Id);

        HashSet<Guid>? tenantAllowedPermissionIds = null;
        if (role.TenantId.HasValue)
        {
            var tenantPermIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                role.TenantId.Value,
                ct
            );
            tenantAllowedPermissionIds = tenantPermIds.ToHashSet();
        }

        var validAssignments =
            new List<(Guid PermissionId, string? Scope, List<string>? Restrictions)>();
        foreach (var (permissionId, scope, restrictions) in requestedAssignments)
        {
            if (!permissionsById.TryGetValue(permissionId, out var permission))
                continue;

            var permissionCode = $"{permission.Resource}.{permission.Action}";
            if (!userPermissionCodes.Contains(permissionCode))
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    _l["role.permissionEscalation", new { permission = permissionCode }]
                );
            }

            // PlatformOnly permissions are NEVER grantable to a tenant-scoped role --
            // same invariant TenantPermissionManager already enforces on its own two
            // grant paths (module/feature sync, bundle sync). This manual assignment
            // endpoint is a third path into RolePermission and didn't re-apply it.
            if (permission.PlatformOnly && role.TenantId.HasValue)
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    _l[
                        "role.platformOnlyPermissionOnTenantRole",
                        new { permission = permissionCode }
                    ]
                );
            }

            // A tenant role cannot be assigned a capability that the tenant does not possess
            if (
                role.TenantId.HasValue
                && tenantAllowedPermissionIds != null
                && !tenantAllowedPermissionIds.Contains(permissionId)
            )
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    _l["role.tenantLacksPermission", new { permission = permissionCode }]
                );
            }

            var effectiveScope = scope;
            List<string>? effectiveRestrictions = restrictions;

            if (!_currentUser.IsSystemProtectedAdmin)
            {
                if (
                    !string.IsNullOrWhiteSpace(effectiveScope)
                    && AccountScopePolicyHelper.ScopeRank(effectiveScope) >= 3
                )
                {
                    return Error.Forbidden(
                        ErrorCodes.PermissionEscalation,
                        _l["role.permissionEscalation", new { permission = permissionCode }]
                    );
                }

                if (_currentUser.PermissionScopes.TryGetValue(permissionCode, out var callerScope))
                {
                    if (string.IsNullOrWhiteSpace(effectiveScope))
                    {
                        effectiveScope = callerScope;
                    }
                    else if (
                        AccountScopePolicyHelper.ScopeRank(effectiveScope)
                        > AccountScopePolicyHelper.ScopeRank(callerScope)
                    )
                    {
                        return Error.Forbidden(
                            ErrorCodes.PermissionEscalation,
                            _l["role.permissionEscalation", new { permission = permissionCode }]
                        );
                    }
                }

                var callerRestricted = _currentUser
                    .RestrictedFields.Where(kv =>
                        string.Equals(
                            kv.Key,
                            permission.Resource,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    .SelectMany(kv => kv.Value)
                    .ToList();
                if (callerRestricted.Count > 0)
                {
                    effectiveRestrictions = (effectiveRestrictions ?? [])
                        .Concat(callerRestricted)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
            }

            validAssignments.Add((permissionId, effectiveScope, effectiveRestrictions));
        }

        // Tier 1 field-level security, ruling R6, the ROLE-RESTRICTION half of the guard.
        // A currently-required custom field may not be added to a restriction list: a
        // save can never omit it, so a caller restricted from supplying it would be
        // holding a role that makes every record of that entity type unsavable to them.
        // Checked here, before step 4's nuke-and-pave, so a rejection leaves the role's
        // existing permissions untouched -- consistent with every other validation gate
        // above running before any mutation. Grouped by resource so a role naming the
        // same resource on more than one permission (e.g. both .view and .update) costs
        // one lookup, not one per assignment.
        var resourcesWithRestrictions = validAssignments
            .Where(a => a.Restrictions is { Count: > 0 })
            .Select(a => permissionsById[a.PermissionId].Resource)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in resourcesWithRestrictions)
        {
            // Never null by contract (see ICustomFieldRequiredFieldsQuery), but
            // defended anyway: a bug in an implementation must not turn into an
            // unhandled NullReferenceException on a request that would otherwise
            // succeed cleanly.
            var requiredKeys =
                await _requiredFields.GetRequiredFieldKeysAsync(resource, ct)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (permissionId, _, restrictions) in validAssignments)
            {
                if (restrictions is not { Count: > 0 })
                {
                    continue;
                }
                if (
                    !string.Equals(
                        permissionsById[permissionId].Resource,
                        resource,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    continue;
                }

                var conflicting = restrictions.Where(requiredKeys.Contains).ToList();
                if (conflicting.Count > 0)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l[
                            "fieldRestriction.requiredFieldCannotBeRestricted",
                            new { field = string.Join(", ", conflicting) }
                        ]
                    );
                }
            }
        }

        var newPermissionCodes = new HashSet<string>(
            validAssignments.Select(a =>
            {
                var p = permissionsById[a.PermissionId];
                return $"{p.Resource}.{p.Action}";
            }),
            StringComparer.OrdinalIgnoreCase
        );

        return (validAssignments, newPermissionCodes);
    }
}
