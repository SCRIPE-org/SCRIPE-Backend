using Core.Application.Abstractions;
using Core.Application.Caching;
using Identity.Application.Queries.Role;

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
        CancellationToken ct,
        IReadOnlyList<Guid>? affectedRoleIds = null,
        IIdEncryptionService? idEncryption = null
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

            if (affectedRoleIds is { Count: > 0 })
            {
                var platformRoleTokens = CollectPlatformRoleTokens(affectedRoleIds, idEncryption);
                foreach (var roleToken in platformRoleTokens)
                {
                    await cacheService.RemoveByPrefixAsync(
                        $"Roles:permissions:{roleToken}::scope:t=platform;",
                        ct
                    );
                    await cacheService.RemoveByPrefixAsync(
                        $"Roles:{roleToken}::scope:t=platform;",
                        ct
                    );
                }
            }

            await cacheService.RemoveByPrefixAsync("Tenant:", ct);
        }
    }

    private static HashSet<string> CollectPlatformRoleTokens(
        IReadOnlyList<Guid> affectedRoleIds,
        IIdEncryptionService? idEncryption
    )
    {
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        foreach (var roleId in affectedRoleIds)
        {
            if (roleId == Guid.Empty)
                continue;

            var encrypted = idEncryption?.Encrypt(roleId);
            if (!string.IsNullOrWhiteSpace(encrypted))
            {
                var canonical = GetRoleByIdQuery.NormalizeToken(encrypted);
                tokens.Add(canonical);
                var padLen = (4 - (canonical.Length % 4)) % 4;
                if (padLen > 0)
                {
                    tokens.Add(canonical + new string('=', padLen));
                }

                if (!string.Equals(encrypted, canonical, StringComparison.Ordinal))
                {
                    tokens.Add(encrypted);
                }
            }
            else
            {
                tokens.Add(roleId.ToString("D"));
                tokens.Add(roleId.ToString("N"));
            }
        }

        return tokens;
    }
}
