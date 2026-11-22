using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Auth;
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
    /// Three independent checks:
    /// (1) A non-super-admin cannot impersonate a super-admin.
    /// (2) The target must hold no permission the caller lacks.
    /// (3) The target must be at least as restricted as the caller, field for field.
    /// </summary>
    private Error? CheckTargetPrivilegeCeiling(
        Identity.Domain.Entities.Admin target,
        TokenGenerationModel tokenData
    )
    {
        // (1) A non-super-admin may never impersonate a super admin. Checked first and
        // separately from the permission comparison below, rather than relying on it:
        // if a super admin's role grants were ever incomplete, the set comparison
        // could pass while this obviously should not.
        if (target.IsSuperAdmin && !_currentUser.IsSuperAdmin)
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

        return null;
    }
}
