using Core.Application.Abstractions;

namespace Identity.Application.Commands.IdentityProvider;

/// <summary>
/// Resolves which tenant scope an identity-provider operation targets and enforces ownership.
/// </summary>
/// <remarks>
/// <see cref="Identity.Domain.Interfaces.IIdentityProviderRepository.GetByIdAsync(System.Guid, System.Threading.CancellationToken)"/>
/// deliberately bypasses the ambient EF tenant filter, so every handler that loads a provider by id
/// MUST verify <see cref="OwnsProvider"/> before reading or mutating it.
/// </remarks>
public static class IdentityProviderScope
{
    /// <summary>
    /// Whether the caller is a platform-level system-protected admin principal (home tenant is null),
    /// independent of any X-Tenant-Context drill-down.
    /// </summary>
    public static bool IsPlatformPrincipal(ICurrentUser user) =>
        user.IsAuthenticated
        && user.IsAdmin
        && !user.ClaimTenantId.HasValue
        && user.IsSystemProtectedAdmin;

    /// <summary>
    /// Resolves the tenant scope (null = platform-wide providers) for the caller.
    /// An explicit <paramref name="targetTenantId"/> requires system-protected authority or
    /// verified <see cref="ICurrentUser.CanAccessTenant"/> access.
    /// </summary>
    public static (bool Allowed, Guid? TenantId) Resolve(ICurrentUser user, Guid? targetTenantId)
    {
        if (targetTenantId.HasValue)
        {
            var canManageTarget =
                user.IsAuthenticated
                && user.IsAdmin
                && !user.ClaimTenantId.HasValue
                && (user.IsSystemProtectedAdmin || user.CanAccessTenant(targetTenantId));
            return canManageTarget ? (true, targetTenantId) : (false, null);
        }

        if (!user.TenantId.HasValue && !user.IsSystemProtectedAdmin)
        {
            return (false, null);
        }

        // Tenant admins switched into another tenant via TenantMembership remain bound to
        // their immutable home ClaimTenantId, never the ambient X-Tenant-Context TenantId.
        if (user.ClaimTenantId.HasValue)
        {
            return (true, user.ClaimTenantId.Value);
        }

        return (true, user.TenantId);
    }

    /// <summary>Whether a provider row belongs to the resolved scope.</summary>
    public static bool OwnsProvider(
        Identity.Domain.Entities.IdentityProvider provider,
        Guid? scopeTenantId
    ) => provider.TenantId == scopeTenantId;
}
