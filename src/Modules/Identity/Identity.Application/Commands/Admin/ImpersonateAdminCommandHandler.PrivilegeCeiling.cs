using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Partial implementation of <see cref="ImpersonateAdminCommandHandler"/> handling privilege ceiling and permission checks.
/// </summary>
public sealed partial class ImpersonateAdminCommandHandler
{
    /// <summary>
    /// Refuses impersonation of a target more privileged than the caller. Returns null
    /// when the target is within the caller's own ceiling.
    ///
    /// Four independent checks:
    /// (1) A non-super-admin cannot impersonate a super-admin (or system-protected admin).
    /// (2) The target must hold no permission the caller lacks.
    /// (3) The target must be at least as restricted as the caller, field for field.
    /// (4) The caller's permission data scope (and hierarchy capability) must dominate the target's per permission.
    /// </summary>
    private Error? CheckTargetPrivilegeCeiling(
        Identity.Domain.Entities.Admin target,
        TokenGenerationModel tokenData
    )
    {
        // (1) A non-super-admin may never impersonate a super admin or system-protected admin.
        if (tokenData.IsSystemProtectedAdmin || (target.IsSuperAdmin && !_currentUser.IsSuperAdmin))
        {
            return Error.Forbidden(
                ErrorCodes.PermissionEscalation,
                _l["admin.cannotImpersonateHigherPrivilege"]
            );
        }

        // (2) The target must hold no permission the caller lacks.
        //
        // Compared as exact codes, which is correct here because this codebase stores
        // permissions expanded without wildcard grants.
        var callerPermissions = _currentUser.Permissions.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );
        if (tokenData.Permissions.Any(permission => !callerPermissions.Contains(permission)))
        {
            return Error.Forbidden(
                ErrorCodes.PermissionEscalation,
                _l["admin.cannotImpersonateHigherPrivilege"]
            );
        }

        // (3) The target must be at least as restricted as the caller, field for field.
        //
        // Permissions and field restrictions are independent axes: two admins can hold
        // an identical permission set while one is restricted from specific fields and the
        // other is not. Check (2) passes in that case, so this check ensures complete parity.
        var callerRestrictions = _currentUser.RestrictedFields;
        if (callerRestrictions is not null)
        {
            foreach (var (resource, callerFields) in callerRestrictions)
            {
                if (callerFields is null || callerFields.Count == 0)
                {
                    continue;
                }

                var targetFields =
                    tokenData.RestrictedFields is not null
                    && tokenData.RestrictedFields.TryGetValue(resource, out var found)
                    && found is not null
                        ? found.ToHashSet(StringComparer.OrdinalIgnoreCase)
                        : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (callerFields.Any(field => !targetFields.Contains(field)))
                {
                    return Error.Forbidden(
                        ErrorCodes.PermissionEscalation,
                        _l["admin.cannotImpersonateHigherPrivilege"]
                    );
                }
            }
        }

        // (4) Permission data-scope ceiling: impersonator scope rank must dominate target scope
        // rank for every permission held by the target, and target hierarchy traversal cannot
        // exceed caller hierarchy capability (exempting platform system-protected callers whose
        // TenantHierarchyPath is legitimately null across tenant boundaries).
        var isPlatformSystemProtected =
            !_currentUser.TenantId.HasValue && _currentUser.IsSystemProtectedAdmin;
        if (!isPlatformSystemProtected && !string.IsNullOrEmpty(tokenData.HierarchyPath))
        {
            if (string.IsNullOrEmpty(_currentUser.TenantHierarchyPath))
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    _l["admin.cannotImpersonateHigherPrivilege"]
                );
            }

            var normalizedCallerPath = _currentUser.TenantHierarchyPath.TrimEnd('/') + "/";
            var normalizedTargetPath = tokenData.HierarchyPath.TrimEnd('/') + "/";
            if (
                !normalizedTargetPath.StartsWith(
                    normalizedCallerPath,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    _l["admin.cannotImpersonateHigherPrivilege"]
                );
            }
        }

        var callerScopes = _currentUser.PermissionScopes;
        var targetScopes = tokenData.PermissionScopes;

        foreach (var permission in tokenData.Permissions)
        {
            var targetScopeStr =
                targetScopes is not null
                && targetScopes.TryGetValue(permission, out var explicitTargetScope)
                && !string.IsNullOrWhiteSpace(explicitTargetScope)
                    ? explicitTargetScope
                    : "own_tenant";

            var callerScopeStr =
                callerScopes is not null
                && callerScopes.TryGetValue(permission, out var explicitCallerScope)
                && !string.IsNullOrWhiteSpace(explicitCallerScope)
                    ? explicitCallerScope
                    : "own_tenant";

            if (
                AccountScopePolicyHelper.ScopeRank(targetScopeStr)
                > AccountScopePolicyHelper.ScopeRank(callerScopeStr)
            )
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    _l["admin.cannotImpersonateHigherPrivilege"]
                );
            }
        }

        return null;
    }
}
