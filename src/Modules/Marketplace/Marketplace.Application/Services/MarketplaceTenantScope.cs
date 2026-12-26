using Core.Application.Abstractions;
using Marketplace.Domain.Entities;

namespace Marketplace.Application.Services;

/// <summary>
/// Shared tenant-ownership and sensitive-field projection helpers for Marketplace handlers.
/// Keeps caller-tenant resolution consistent with <c>GetAppPurchasesQueryHandler</c> while
/// failing closed with <c>NotFound</c> (D4) on cross-tenant lookups and mutations.
/// </summary>
internal static class MarketplaceTenantScope
{
    public static Guid? ResolveCallerTenantId(ICurrentUser currentUser) =>
        currentUser.ContextTenantId ?? currentUser.EffectiveTenantId ?? currentUser.TenantId;

    public static bool CanAccessTenant(ICurrentUser currentUser, Guid ownerTenantId)
    {
        var callerTenantId = ResolveCallerTenantId(currentUser);
        return callerTenantId.HasValue
            ? callerTenantId.Value == ownerTenantId
            : currentUser.IsSystemProtectedAdmin;
    }

    /// <summary>
    /// Projects <see cref="DeveloperProfile.StripeConnectAccountId"/> only when the caller is
    /// not FLS-restricted on <c>developerprofile.StripeConnectAccountId</c> AND is either a
    /// platform-protected admin or the owning tenant holding <c>developerpayouts.view</c>.
    /// </summary>
    public static string? ProjectStripeConnectAccountId(
        DeveloperProfile profile,
        ICurrentUser currentUser
    )
    {
        if (
            currentUser.RestrictedFields.TryGetValue("developerprofile", out var restricted)
            && restricted.Contains(
                nameof(DeveloperProfile.StripeConnectAccountId),
                StringComparer.OrdinalIgnoreCase
            )
        )
        {
            return null;
        }

        var callerTenantId = ResolveCallerTenantId(currentUser);
        var authorized =
            currentUser.IsSystemProtectedAdmin
            || (
                callerTenantId.HasValue
                && callerTenantId.Value == profile.TenantId
                && currentUser.HasPermission("developerpayouts.view")
            );
        return authorized ? profile.StripeConnectAccountId : null;
    }
}
