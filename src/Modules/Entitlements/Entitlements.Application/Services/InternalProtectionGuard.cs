using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.ReferenceData;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Services;

/// <summary>
/// Centralized guards preventing commercial subscription, billing, or edition mutations
/// against internal company workspaces (<c>TenantKind.Internal</c>) and internal editions
/// (<c>EditionScope.Internal</c>).
/// </summary>
public static class InternalProtectionGuard
{
    /// <summary>
    /// Returns true if <paramref name="tenantId"/> belongs to an internal company workspace.
    /// Always treats <see cref="InternalTenantConstants.ScripeTenantId"/> as internal even when
    /// <paramref name="tenantInfoResolver"/> is omitted in unit tests.
    /// </summary>
    /// <param name="tenantId">The target tenant identifier.</param>
    /// <param name="tenantInfoResolver">Optional resolver for tenant classification lookups.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns><c>true</c> if the tenant is internal; otherwise, <c>false</c>.</returns>
    public static async Task<bool> IsInternalTenantAsync(
        Guid tenantId,
        ITenantInfoResolver? tenantInfoResolver,
        CancellationToken ct = default
    )
    {
        if (tenantId == InternalTenantConstants.ScripeTenantId)
            return true;

        if (tenantInfoResolver is null)
            return false;

        var info = await tenantInfoResolver.GetByIdAsync(tenantId, ct);
        return info?.IsInternal == true;
    }

    /// <summary>
    /// Returns a standardized Forbidden error when an edition is internal.
    /// </summary>
    /// <param name="localizer">The localizer used to resolve the error message.</param>
    /// <returns>A forbidden <see cref="Error"/> protecting the internal edition.</returns>
    public static Error ForbiddenEdition(ILocalizer localizer) =>
        Error.Forbidden(
            ErrorCodes.Forbidden,
            ResolveMessage(
                localizer,
                "edition.internalProtected",
                "Internal company editions are platform-protected and cannot be modified or deleted."
            )
        );

    /// <summary>
    /// Returns a standardized Forbidden error when an internal tenant or internal subscription
    /// is targeted by a commercial subscription or billing operation.
    /// </summary>
    /// <param name="localizer">Optional localizer used to resolve the error message.</param>
    /// <returns>A forbidden <see cref="Error"/> protecting the internal subscription.</returns>
    public static Error ForbiddenInternalSubscription(ILocalizer? localizer = null) =>
        Error.Forbidden(
            ErrorCodes.Forbidden,
            ResolveMessage(
                localizer,
                "subscription.internalTenantProtected",
                "Internal company tenant subscriptions cannot be modified or canceled via commercial billing workflows."
            )
        );

    /// <summary>
    /// Returns true when the subscription belongs to an internal tenant or references an internal edition.
    /// </summary>
    /// <param name="subscription">The subscription record to inspect.</param>
    /// <param name="tenantInfoResolver">Optional resolver for tenant classification lookups.</param>
    /// <param name="editionRepo">Optional edition repository used when navigation is unloaded.</param>
    /// <param name="ct">A cancellation token.</param>
    /// <returns><c>true</c> if the subscription or its edition is internal; otherwise, <c>false</c>.</returns>
    public static async Task<bool> IsInternalSubscriptionAsync(
        TenantSubscription subscription,
        ITenantInfoResolver? tenantInfoResolver,
        IEditionRepository? editionRepo,
        CancellationToken ct = default
    )
    {
        if (await IsInternalTenantAsync(subscription.TenantId, tenantInfoResolver, ct))
            return true;

        if (subscription.Edition?.IsInternal == true)
            return true;

        if (editionRepo is not null)
        {
            var edition = await editionRepo.GetByIdAsync(subscription.EditionId, ct);
            if (edition?.IsInternal == true)
                return true;
        }

        return false;
    }

    private static string ResolveMessage(ILocalizer? localizer, string key, string fallback)
    {
        if (localizer is null)
            return fallback;

        var localized = localizer[key];
        return string.IsNullOrWhiteSpace(localized) || localized == key ? fallback : localized;
    }
}
