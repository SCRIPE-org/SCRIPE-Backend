namespace Identity.Application.Queries.Menu;

/// <summary>
/// Route flattening and visibility helpers for <see cref="GetAuthorizedRoutesQueryHandler"/>.
/// </summary>
public sealed partial class GetAuthorizedRoutesQueryHandler
{
    private async Task<HashSet<string>> ResolveEnabledFeatureFlagsAsync(
        IEnumerable<string?> featureFlags,
        Guid? tenantId,
        bool isSuperAdmin,
        CancellationToken ct
    )
    {
        var flags = featureFlags
            .Where(flag => !string.IsNullOrWhiteSpace(flag))
            .Select(flag => flag!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var enabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (flags.Count == 0)
            return enabled;

        if (isSuperAdmin)
        {
            enabled.UnionWith(flags);
            return enabled;
        }

        if (!tenantId.HasValue)
            return enabled;

        foreach (var flag in flags)
        {
            if (await _featureChecker.IsEnabledAsync(tenantId.Value, flag, ct))
                enabled.Add(flag);
        }

        return enabled;
    }

    private bool IsVisible(
        Identity.Domain.Entities.MenuItem item,
        HashSet<string> permissions,
        Guid? adminTenantId,
        bool isSuperAdmin,
        HashSet<Guid> explicitlyVisible,
        HashSet<Guid> explicitlyHidden,
        HashSet<string> enabledFeatureFlags
    )
    {
        // Context gating applies to every admin, including SuperAdmin — a route that
        // only makes sense inside a tenant (or only at platform level) is never
        // in-context for someone who hasn't drilled into one, regardless of role.
        //   RequiresTenantContext  → item only makes sense inside a tenant (Catalog, Installed…)
        //   RequiresPlatformContext → item only makes sense at platform level (Definitions…)
        if (item.RequiresTenantContext && !adminTenantId.HasValue)
            return false;
        if (item.RequiresPlatformContext && adminTenantId.HasValue)
            return false;

        // SuperAdmin bypasses the remaining permission/visibility gates — they must be
        // able to reach every in-context route so the route guard (frontend allRoutes
        // check) never blocks them.
        if (isSuperAdmin)
            return true;

        if (explicitlyHidden.Contains(item.Id))
            return false;
        if (explicitlyVisible.Contains(item.Id))
            return true;

        if (
            !string.IsNullOrEmpty(item.FeatureFlag)
            && !enabledFeatureFlags.Contains(item.FeatureFlag)
        )
            return false;

        if (
            !string.IsNullOrEmpty(item.Resource)
            && !MenuPermissionEvaluator.HasResourceViewPermission(item.Resource, permissions)
        )
            return false;

        return true;
    }

    private static List<Identity.Domain.Entities.MenuItem> ApplyHiddenOverrides(
        List<Identity.Domain.Entities.MenuItem> items,
        IReadOnlyList<Identity.Domain.Entities.TenantMenuOverride> overrides
    )
    {
        var hiddenIds = overrides.Where(o => o.IsHidden).Select(o => o.MenuItemId).ToHashSet();
        return items.Where(m => !hiddenIds.Contains(m.Id)).ToList();
    }

    private static IEnumerable<string> ExtractRoutes(
        IEnumerable<Identity.Domain.Entities.MenuItem> items
    )
    {
        foreach (var item in items)
        {
            if (!string.IsNullOrEmpty(item.Href) && !item.Href.StartsWith('#'))
                yield return item.Href;
        }
    }
}
