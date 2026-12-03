using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Identity.Application.Services;

/// <summary>
/// Permission, scope-rank, and forbidden-error helpers for <see cref="AccountScopePolicyHelper"/>.
/// </summary>
internal static partial class AccountScopePolicyHelper
{
    internal static Error Forbidden(ILocalizer l, string? code = null, string? key = null) =>
        Error.Forbidden(code ?? ErrorCodes.Forbidden, l[key ?? "auth.forbidden"]);

    internal static bool IsSystemProtectedAdmin(ICurrentUser user) =>
        !user.IsMembershipContext && !user.IsPersonalAccessToken && user.IsSystemProtectedAdmin;

    internal static bool HasPermission(ICurrentUser user, string permission) =>
        user.HasPermission(permission);

    internal static bool HasPermissionForTenant(
        ICurrentUser user,
        string permission,
        Guid? tenantId
    ) => user.HasPermissionForTenant(permission, tenantId);

    internal static bool CanAccessTenant(ICurrentUser user, Guid tenantId) =>
        user.CanAccessTenant(tenantId);

    internal static int ScopeRank(string? scope) =>
        scope?.Trim().ToLowerInvariant() switch
        {
            "own" => 0,
            "own_tenant" => 1,
            "hierarchy" or "context_tenant" => 2,
            "all_tenants" or "all" or "global" => 3,
            _ => 1,
        };
}
