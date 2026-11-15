using System.Text.Json;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Visibility and permission filtering helpers for <see cref="GetAuthorizedNavigationQueryHandler"/>.
/// </summary>
public sealed partial class GetAuthorizedNavigationQueryHandler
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
        if (item.RequiresTenantContext && !adminTenantId.HasValue)
            return false;

        if (item.RequiresPlatformContext && adminTenantId.HasValue)
            return false;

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

        if (!string.IsNullOrEmpty(item.Resource))
        {
            if (!MenuPermissionEvaluator.HasResourceViewPermission(item.Resource, permissions))
                return false;
        }

        if (!string.IsNullOrEmpty(item.TenantScopeJson))
        {
            try
            {
                var scopedTenants = JsonSerializer.Deserialize<List<Guid>>(item.TenantScopeJson);
                if (scopedTenants != null && scopedTenants.Count > 0)
                {
                    if (!adminTenantId.HasValue)
                        return false;
                    if (!scopedTenants.Contains(adminTenantId.Value))
                        return false;
                }
            }
            catch
            {
                // Invalid JSON, treat as no scope
            }
        }

        return true;
    }

    private static Dictionary<Guid, Identity.Domain.Entities.TenantMenuOverride> ResolveOverrides(
        IReadOnlyList<Identity.Domain.Entities.TenantMenuOverride> overrides
    )
    {
        var result = new Dictionary<Guid, Identity.Domain.Entities.TenantMenuOverride>();
        var grouped = overrides.GroupBy(o => o.MenuItemId);
        foreach (var group in grouped)
        {
            var winner = group.OrderBy(o => o.Scope).First();
            result[group.Key] = winner;
        }
        return result;
    }

    /// <summary>
    /// Resolves workspace unlocks from Entitlements-owned feature definitions only.
    /// When Entitlements is absent, the registered NoOpFeatureChecker keeps module hosts usable.
    /// </summary>
    private async Task<bool> IsModuleUnlockedAsync(
        string featureFlag,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        // Tenant-context check unconditional, before any SuperAdmin bypass -- matches
        // the pattern established for every other tenant-context gate in this file.
        // Inert today (the JIT caller's own "Check 1" already blocks no-tenant Module
        // workspaces before this is reached), kept unconditional anyway as defense in
        // depth against this private method being reused or that upstream check
        // changing shape later.
        if (!tenantId.HasValue)
            return false;

        if (_currentUser.IsSuperAdmin)
            return true;

        return await _featureChecker.IsEnabledAsync(tenantId.Value, featureFlag, ct);
    }

    private static List<Identity.Domain.Entities.MenuItem> ApplyOverrides(
        List<Identity.Domain.Entities.MenuItem> items,
        Dictionary<Guid, Identity.Domain.Entities.TenantMenuOverride> overrides
    )
    {
        var result = new List<Identity.Domain.Entities.MenuItem>();
        foreach (var item in items)
        {
            if (!overrides.TryGetValue(item.Id, out var ov))
            {
                result.Add(item);
                continue;
            }
            if (ov.IsHidden)
                continue;

            // Clone the item before mutation — GetAllActiveAsync uses AsNoTracking() so
            // this is safe, but cloning makes the intent explicit and guards against
            // future repository changes that might re-enable tracking.
            var clone = item.ShallowClone();
            if (!string.IsNullOrEmpty(ov.NameEnOverride))
                clone.NameEn = ov.NameEnOverride;
            if (!string.IsNullOrEmpty(ov.NameArOverride))
                clone.NameAr = ov.NameArOverride;
            if (ov.OrderOverride.HasValue)
                clone.Order = ov.OrderOverride.Value;
            if (ov.ParentMenuItemIdOverride.HasValue)
            {
                clone.ParentMenuItemId =
                    ov.ParentMenuItemIdOverride.Value == Guid.Empty
                        ? null
                        : ov.ParentMenuItemIdOverride.Value;
            }
            result.Add(clone);
        }
        return result;
    }
}
