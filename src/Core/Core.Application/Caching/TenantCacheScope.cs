namespace Core.Application.Caching;

/// <summary>
/// Normalizes tenant-prefixed cache keys and prefix invalidations so tenant mutations
/// never evict cached data belonging to other tenants.
/// </summary>
public static class TenantCacheScope
{
    private static readonly string[] GlobalCatalogPrefixes =
    [
        "Editions:",
        "EditionVersions:",
        "EditionCategories:",
        "Features:",
        "OnboardingQuestions:",
        "RecommendationRules:",
        "Workspaces:",
        "MenuItems:",
        "Tenant:",
        "CustomFields:EntityTypes",
        "AuthorizedNavigation:",
        "Integrations:",
    ];

    /// <summary>
    /// Returns <c>true</c> when <paramref name="keyOrPrefix"/> represents a platform-global
    /// catalog entry that is intentionally shared or invalidated across tenants.
    /// </summary>
    public static bool IsGlobalCatalogPrefix(string keyOrPrefix)
    {
        if (string.IsNullOrWhiteSpace(keyOrPrefix))
            return false;

        foreach (var prefix in GlobalCatalogPrefixes)
        {
            if (keyOrPrefix.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Prepends the tenant scope token (<c>t=&lt;guid&gt;:</c>) to tenant-owned cache keys and
    /// invalidation prefixes while leaving platform-global catalog prefixes unchanged.
    /// </summary>
    public static string BuildScopedPrefix(Guid? tenantId, string keyOrPrefix)
    {
        if (
            tenantId is Guid id
            && id != Guid.Empty
            && !string.IsNullOrWhiteSpace(keyOrPrefix)
            && !IsGlobalCatalogPrefix(keyOrPrefix)
        )
        {
            return $"t={id:N}:{keyOrPrefix}";
        }

        return keyOrPrefix;
    }
}
