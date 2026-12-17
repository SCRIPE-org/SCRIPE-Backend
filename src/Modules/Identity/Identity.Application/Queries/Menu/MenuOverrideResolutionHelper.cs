using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Deterministic precedence resolver and cycle validator for <see cref="TenantMenuOverride"/> rows
/// so navigation evaluation and override hierarchy validation always agree on effective parentage.
/// </summary>
internal static class MenuOverrideResolutionHelper
{
    /// <summary>
    /// Resolves effective overrides keyed by <see cref="TenantMenuOverride.MenuItemId"/>.
    /// Organization (<see cref="MenuOverrideScope.Tenant"/>) overrides are applied first so personal
    /// (<see cref="MenuOverrideScope.User"/>) overrides always take deterministic precedence regardless
    /// of repository row ordering.
    /// </summary>
    public static Dictionary<Guid, TenantMenuOverride> ResolveEffectiveByMenuItem(
        IEnumerable<TenantMenuOverride>? overrides
    )
    {
        var resolved = new Dictionary<Guid, TenantMenuOverride>();
        if (overrides is null)
        {
            return resolved;
        }

        foreach (
            var ov in overrides
                .OrderBy(o => o.Scope == MenuOverrideScope.User ? 1 : 0)
                .ThenBy(o => o.ModifiedAt ?? o.CreatedAt)
                .ThenBy(o => o.Id)
        )
        {
            resolved[ov.MenuItemId] = ov;
        }

        return resolved;
    }

    /// <summary>
    /// Validates whether saving a menu override would introduce a parent cycle in the caller's
    /// effective hierarchy or (for organization-wide tenant overrides) any tenant user's effective
    /// personal hierarchy.
    /// </summary>
    public static async Task<bool> WouldCreateParentCycleAsync(
        IMenuItemRepository menuItemRepository,
        ITenantMenuOverrideRepository overrideRepository,
        Guid menuItemId,
        Guid? proposedParentOverride,
        MenuOverrideScope scope,
        Guid? adminId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var baseParentById = await LoadBaseParentMapAsync(menuItemRepository, ct);
        var rawOverrides = (
            await overrideRepository.GetResolvedOverridesAsync(adminId, tenantId, ct)
        ) ?? [];

        var simulatedOverrides = rawOverrides
            .Where(o => !(o.Scope == scope && o.MenuItemId == menuItemId))
            .ToList();

        simulatedOverrides.Add(
            new TenantMenuOverride
            {
                MenuItemId = menuItemId,
                Scope = scope,
                AdminId = adminId,
                TenantId = tenantId,
                ParentMenuItemIdOverride = proposedParentOverride,
            }
        );

        if (HasCycleFromNode(BuildParentMap(baseParentById, simulatedOverrides), menuItemId))
        {
            return true;
        }

        if (scope == MenuOverrideScope.Tenant && tenantId.HasValue)
        {
            var beforeTenantOverrides = rawOverrides
                .Where(o => o.Scope == MenuOverrideScope.Tenant)
                .ToList();
            var afterTenantOverrides = simulatedOverrides
                .Where(o => o.Scope == MenuOverrideScope.Tenant)
                .ToList();
            return await WouldAffectAnyTenantUserAsync(
                baseParentById,
                overrideRepository,
                beforeTenantOverrides,
                afterTenantOverrides,
                menuItemId,
                tenantId.Value,
                ct
            );
        }

        return false;
    }

    /// <summary>
    /// Validates whether deleting an existing menu override would expose a parent cycle involving
    /// the deleted item's ancestry in the caller's effective hierarchy or (for organization-wide
    /// tenant overrides) any tenant user's effective personal hierarchy, while permitting
    /// incremental repair when unrelated pre-existing cycles exist elsewhere.
    /// </summary>
    public static async Task<bool> WouldCreateParentCycleOnDeleteAsync(
        IMenuItemRepository? menuItemRepository,
        ITenantMenuOverrideRepository overrideRepository,
        TenantMenuOverride existing,
        CancellationToken ct,
        IReadOnlyCollection<Guid>? additionalExcludedOverrideIds = null
    )
    {
        if (menuItemRepository is null)
        {
            return false;
        }

        var baseParentById = await LoadBaseParentMapAsync(menuItemRepository, ct);
        var targetAdminId = existing.Scope == MenuOverrideScope.User ? existing.AdminId : null;
        var rawOverrides = (
            await overrideRepository.GetResolvedOverridesAsync(targetAdminId, existing.TenantId, ct)
        ) ?? [];

        var remainingOverrides = rawOverrides
            .Where(o =>
                o.Id != existing.Id
                && (
                    additionalExcludedOverrideIds is null
                    || !additionalExcludedOverrideIds.Contains(o.Id)
                )
            )
            .ToList();
        var afterParentMap = BuildParentMap(baseParentById, remainingOverrides);
        if (HasCycleFromNode(afterParentMap, existing.MenuItemId))
        {
            return true;
        }

        if (existing.Scope == MenuOverrideScope.Tenant && existing.TenantId.HasValue)
        {
            var beforeTenantOverrides = rawOverrides
                .Where(o => o.Scope == MenuOverrideScope.Tenant)
                .ToList();
            var afterTenantOverrides = remainingOverrides
                .Where(o => o.Scope == MenuOverrideScope.Tenant)
                .ToList();
            return await WouldAffectAnyTenantUserAsync(
                baseParentById,
                overrideRepository,
                beforeTenantOverrides,
                afterTenantOverrides,
                existing.MenuItemId,
                existing.TenantId.Value,
                ct
            );
        }

        return false;
    }

    private static async Task<bool> WouldAffectAnyTenantUserAsync(
        IReadOnlyDictionary<Guid, Guid?> baseParentById,
        ITenantMenuOverrideRepository overrideRepository,
        IReadOnlyList<TenantMenuOverride> beforeTenantOverrides,
        IReadOnlyList<TenantMenuOverride> afterTenantOverrides,
        Guid targetMenuItemId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var userOverrides = (
            await overrideRepository.GetActiveUserOverridesForTenantAsync(tenantId, ct)
        ) ?? [];

        foreach (
            var adminGroup in userOverrides
                .Where(o => o.AdminId.HasValue)
                .GroupBy(o => o.AdminId!.Value)
        )
        {
            var userList = adminGroup.ToList();
            var beforeMap = BuildParentMap(baseParentById, beforeTenantOverrides.Concat(userList));
            var afterMap = BuildParentMap(baseParentById, afterTenantOverrides.Concat(userList));

            beforeMap.TryGetValue(targetMenuItemId, out var beforeParent);
            afterMap.TryGetValue(targetMenuItemId, out var afterParent);
            if (beforeParent == afterParent)
            {
                continue;
            }

            if (HasCycleFromNode(afterMap, targetMenuItemId))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<Dictionary<Guid, Guid?>> LoadBaseParentMapAsync(
        IMenuItemRepository menuItemRepository,
        CancellationToken ct
    )
    {
        var activeItems = (await menuItemRepository.GetAllActiveAsync(ct)) ?? [];
        var baseParentById = new Dictionary<Guid, Guid?>(activeItems.Count + 8);
        foreach (var item in activeItems)
        {
            baseParentById[item.Id] = item.ParentMenuItemId;
        }

        return baseParentById;
    }

    private static Dictionary<Guid, Guid?> BuildParentMap(
        IReadOnlyDictionary<Guid, Guid?> baseParentById,
        IEnumerable<TenantMenuOverride> overrides
    )
    {
        var parentMap = new Dictionary<Guid, Guid?>(baseParentById);
        foreach (var ov in ResolveEffectiveByMenuItem(overrides).Values)
        {
            if (ov.IsDeleted || !ov.ParentMenuItemIdOverride.HasValue)
            {
                continue;
            }

            parentMap[ov.MenuItemId] =
                ov.ParentMenuItemIdOverride.Value == Guid.Empty
                    ? null
                    : ov.ParentMenuItemIdOverride.Value;
        }

        return parentMap;
    }

    internal static bool HasCycleFromNode(
        IReadOnlyDictionary<Guid, Guid?> parentMap,
        Guid startMenuItemId
    )
    {
        var visited = new HashSet<Guid>();
        Guid? cursor = startMenuItemId;
        while (cursor.HasValue && cursor.Value != Guid.Empty)
        {
            if (!visited.Add(cursor.Value))
            {
                return true;
            }

            cursor = parentMap.TryGetValue(cursor.Value, out var nextParent) ? nextParent : null;
        }

        return false;
    }
}
