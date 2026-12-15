using Core.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Unified target-tenant authorization guard for <c>GetTenantSettingsQueryHandler</c> and
/// <c>UpdateTenantSecurityPolicyCommandHandler</c>, ensuring row-version discovery and strict-Sudo
/// security policy mutations obey identical tenant-isolation and delegated <c>ScopeGrant</c> rules.
/// </summary>
internal static class TenantSettingsDelegatedAccessGuard
{
    /// <summary>
    /// Identifies a tenantless non-protected interactive platform administrator eligible to exercise
    /// explicit server-validated <c>ScopeGrant</c> cross-tenant admission, blocking PATs, API keys,
    /// impersonation sessions, standing tenant memberships, non-admin callers, and unauthenticated callers.
    /// </summary>
    internal static bool IsDelegatedPlatformAdmin(ICurrentUser currentUser) =>
        currentUser.IsAuthenticated
        && currentUser.IsAdmin
        && !currentUser.IsPersonalAccessToken
        && !string.Equals(
            currentUser.GetClaim("auth_method"),
            "api_key",
            StringComparison.OrdinalIgnoreCase
        )
        && !currentUser.IsImpersonating
        && !currentUser.IsMembershipContext
        && !currentUser.EffectiveTenantId.HasValue
        && !currentUser.IsSystemProtectedAdmin;

    /// <summary>
    /// Verifies that <paramref name="currentUser"/> is authorized to target <paramref name="targetTenantId"/>
    /// for <paramref name="permission"/> before any cross-tenant RLS elevation or entity load occurs.
    /// </summary>
    internal static async Task<bool> CanAccessTargetTenantAsync(
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        string permission,
        Guid targetTenantId,
        CancellationToken ct
    )
    {
        var accessibleTenantIds = await dataScopeService.GetAccessibleTenantIdsAsync(
            permission,
            ct
        );
        if (accessibleTenantIds is not null)
        {
            if (!accessibleTenantIds.Contains(targetTenantId))
            {
                return false;
            }

            return IsDelegatedPlatformAdmin(currentUser)
                || currentUser.CanAccessTenant(targetTenantId);
        }

        if (IsDelegatedPlatformAdmin(currentUser))
        {
            var effectiveScope = await dataScopeService.GetEffectiveScopeAsync(permission, ct);
            return string.Equals(
                effectiveScope,
                DataScope.AllTenants,
                StringComparison.OrdinalIgnoreCase
            );
        }

        return (currentUser.IsSystemProtectedAdmin || currentUser.EffectiveTenantId.HasValue)
            && currentUser.CanAccessTenant(targetTenantId);
    }
}
