using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Services;
using Identity.Domain.Entities;

namespace Identity.Application.Commands;

public static partial class RoleAssignabilityGuard
{
    private static Result ValidateRolePermissionScopeBounds(
        ICurrentUser currentUser,
        RolePermission rolePermission,
        string permission,
        ILocalizer l
    )
    {
        if (currentUser.IsSuperAdmin)
        {
            return Result.Success();
        }

        if (
            !string.IsNullOrWhiteSpace(rolePermission.RecordScope)
            && RecordScopeNames.TryParse(rolePermission.RecordScope, out var roleRecordScope)
            && roleRecordScope != RecordScopeKind.None
        )
        {
            if (
                !currentUser.PermissionRecordScopes.TryGetValue(
                    permission,
                    out var callerRecordScopeRaw
                )
                || !RecordScopeNames.TryParse(callerRecordScopeRaw, out var callerRecordScope)
                || !BoundGrantEvaluator.ScopeDominates(callerRecordScope, roleRecordScope)
            )
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    l["role.permissionEscalation", new { permission }]
                );
            }
        }

        if (
            currentUser.PermissionScopes.TryGetValue(permission, out var callerScope)
            && AccountScopePolicyHelper.ScopeRank(rolePermission.ScopeOverride)
                > AccountScopePolicyHelper.ScopeRank(callerScope)
        )
        {
            return Error.Forbidden(
                ErrorCodes.PermissionEscalation,
                l["role.permissionEscalation", new { permission }]
            );
        }

        return Result.Success();
    }
}
