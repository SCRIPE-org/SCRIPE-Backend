using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Shared privilege-ceiling enforcement for sensitive administrative operations against
/// another administrator account (impersonation, admin-initiated password reset, and MFA reset).
/// Prevents lateral or upward privilege escalation across roles, permissions, field restrictions,
/// permission data scopes, hierarchy depth, and protected accounts.
/// </summary>
internal static class AdminPrivilegeGuard
{
    /// <summary>
    /// Refuses operations against a target more privileged than <paramref name="caller"/>.
    /// Returns <see langword="null"/> when <paramref name="target"/> is within the caller's ceiling;
    /// otherwise returns an <see cref="Error"/> with <see cref="ErrorCodes.PermissionEscalation"/>.
    /// </summary>
    internal static Error? CheckTargetPrivilegeCeiling(
        ICurrentUser caller,
        Identity.Domain.Entities.Admin target,
        TokenGenerationModel tokenData,
        ILocalizer localizer,
        bool blockProtectedTarget = false,
        string? errorKeyOverride = null
    )
    {
        var errorKey = errorKeyOverride ?? "admin.cannotImpersonateHigherPrivilege";

        if (blockProtectedTarget && target.IsProtected)
        {
            return Error.Forbidden(
                ErrorCodes.AdminProtected,
                localizer["admin.cannotModifyProtected"]
            );
        }

        // (1) Non-super-admin cannot target a super-admin or system-protected admin.
        if (tokenData.IsSystemProtectedAdmin || (target.IsSuperAdmin && !caller.IsSuperAdmin))
        {
            return Error.Forbidden(ErrorCodes.PermissionEscalation, localizer[errorKey]);
        }

        // (2) Target must hold no permission that caller lacks.
        var callerPermissions = caller.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (tokenData.Permissions.Any(permission => !callerPermissions.Contains(permission)))
        {
            return Error.Forbidden(ErrorCodes.PermissionEscalation, localizer[errorKey]);
        }

        // (3) Target must be at least as restricted as caller, field for field.
        var callerRestrictions = caller.RestrictedFields;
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
                    return Error.Forbidden(ErrorCodes.PermissionEscalation, localizer[errorKey]);
                }
            }
        }

        // (4) Hierarchy traversal and permission data-scope rank ceiling.
        var isPlatformSystemProtected = !caller.TenantId.HasValue && caller.IsSystemProtectedAdmin;
        if (!isPlatformSystemProtected && !string.IsNullOrEmpty(tokenData.HierarchyPath))
        {
            if (string.IsNullOrEmpty(caller.TenantHierarchyPath))
            {
                return Error.Forbidden(ErrorCodes.PermissionEscalation, localizer[errorKey]);
            }

            var normalizedCallerPath = caller.TenantHierarchyPath.TrimEnd('/') + "/";
            var normalizedTargetPath = tokenData.HierarchyPath.TrimEnd('/') + "/";
            if (
                !normalizedTargetPath.StartsWith(
                    normalizedCallerPath,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return Error.Forbidden(ErrorCodes.PermissionEscalation, localizer[errorKey]);
            }
        }

        var callerScopes = caller.PermissionScopes;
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
                return Error.Forbidden(ErrorCodes.PermissionEscalation, localizer[errorKey]);
            }
        }

        return null;
    }

    /// <summary>
    /// Enforces caller non-impersonation, active tenant scope, protected-account defense, and
    /// target privilege ceiling via <see cref="IAdminSecurityService"/>.
    /// </summary>
    internal static async Task<Error?> ValidateAdminControlActionAsync(
        ICurrentUser? caller,
        IAdminSecurityService adminSecurityService,
        IDataScopeService dataScopeService,
        IAuditService auditService,
        Identity.Domain.Entities.Admin targetAdminWithRoles,
        string permissionCode,
        ILocalizer localizer,
        CancellationToken ct,
        string? errorKeyOverride = null
    )
    {
        if (caller?.IsImpersonating == true)
        {
            return Error.Forbidden(
                ErrorCodes.ImpersonationWriteForbidden,
                localizer["auth.impersonationWriteForbidden"]
            );
        }

        var accessibleTenantIds = await dataScopeService.GetAccessibleTenantIdsAsync(
            permissionCode,
            ct
        );
        if (!AdminMutationScopeGuard.CanMutateAccount(targetAdminWithRoles, accessibleTenantIds))
        {
            return Error.NotFound(ErrorCodes.NotFound, localizer.NotFound("admin"));
        }

        if (caller is null || !caller.Id.HasValue || caller.Id.Value == Guid.Empty)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, localizer["auth.forbidden"]);
        }

        if (targetAdminWithRoles.IsProtected)
        {
            await auditService.LogSecurityEventAsync(
                AuditEventTypes.PrivilegeEscalationAttempt,
                $"Caller '{caller.Id}' attempted '{permissionCode}' against protected admin '{targetAdminWithRoles.Id}'.",
                ct
            );
            return Error.Forbidden(
                ErrorCodes.AdminProtected,
                localizer["admin.cannotModifyProtected"]
            );
        }

        var targetTokenData = adminSecurityService.ExtractTokenData(targetAdminWithRoles);
        var ceilingError = CheckTargetPrivilegeCeiling(
            caller,
            targetAdminWithRoles,
            targetTokenData,
            localizer,
            blockProtectedTarget: true,
            errorKeyOverride: errorKeyOverride
        );
        if (ceilingError is not null)
        {
            await auditService.LogSecurityEventAsync(
                AuditEventTypes.PrivilegeEscalationAttempt,
                $"Caller '{caller.Id}' blocked by privilege ceiling on '{permissionCode}' for admin '{targetAdminWithRoles.Id}'.",
                ct
            );
            return ceilingError;
        }

        return null;
    }
}
