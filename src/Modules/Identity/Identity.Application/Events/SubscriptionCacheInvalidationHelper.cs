using Core.Application.Abstractions;
using Core.Application.Caching;

namespace Identity.Application.Events;

/// <summary>
/// Shared cache, navigation-stamp, and static catalog eviction helper executed after
/// tenant subscription lifecycle transitions and super-admin permission resynchronizations.
/// </summary>
internal static class SubscriptionCacheInvalidationHelper
{
    internal static async Task InvalidateTenantSubscriptionCachesAsync(
        Guid tenantId,
        IReadOnlyList<Guid>? descendantIds,
        ICacheService? cacheService,
        INavigationCacheStampService? navCacheStampService,
        IStaticNavigationCatalogInvalidator? staticCatalogInvalidator,
        CancellationToken ct
    )
    {
        staticCatalogInvalidator?.InvalidateTenantActivity();

        if (navCacheStampService is not null)
        {
            await navCacheStampService.BumpTenantAsync(tenantId, ct);
            if (descendantIds is not null)
            {
                foreach (var childId in descendantIds)
                {
                    await navCacheStampService.BumpTenantAsync(childId, ct);
                }
            }
        }

        if (cacheService is not null)
        {
            await cacheService.RemoveByPrefixAsync(
                TenantCacheScope.BuildScopedPrefix(tenantId, "Roles:"),
                ct
            );
            await cacheService.RemoveByPrefixAsync(
                TenantCacheScope.BuildScopedPrefix(tenantId, "Permissions:"),
                ct
            );
            if (descendantIds is not null)
            {
                foreach (var childId in descendantIds)
                {
                    if (childId == Guid.Empty)
                        continue;

                    await cacheService.RemoveByPrefixAsync(
                        TenantCacheScope.BuildScopedPrefix(childId, "Roles:"),
                        ct
                    );
                    await cacheService.RemoveByPrefixAsync(
                        TenantCacheScope.BuildScopedPrefix(childId, "Permissions:"),
                        ct
                    );
                }
            }

            await cacheService.RemoveByPrefixAsync("Tenant:", ct);
        }
    }
}
