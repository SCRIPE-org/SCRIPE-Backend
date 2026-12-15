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

        foreach (var ov in overrides.OrderBy(o => o.Scope == MenuOverrideScope.User ? 1 : 0))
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

        if (proposedParentOverride.HasValue)
        {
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
        }

        if (HasAnyCycle(BuildParentMap(baseParentById, simulatedOverrides)))
        {
            return true;
        }

        if (scope == MenuOverrideScope.Tenant && tenantId.HasValue)
        {
            var tenantOverrides = simulatedOverrides
                .Where(o => o.Scope == MenuOverrideScope.Tenant)
                .ToList();
            return await WouldAffectAnyTenantUserAsync(
                baseParentById,
                overrideRepository,
                tenantOverrides,
                tenantId.Value,
                ct
            );
        }

        return false;
    }

    /// <summary>
    /// Validates whether deleting an existing menu override would expose a parent cycle in the
    /// caller's effective hierarchy or (for organization-wide tenant overrides) any tenant user's
    /// effective personal hierarchy.
    /// </summary>
    public static async Task<bool> WouldCreateParentCycleOnDeleteAsync(
        IMenuItemRepository? menuItemRepository,
        ITenantMenuOverrideRepository overrideRepository,
        TenantMenuOverride existing,
        CancellationToken ct
    )
    {
        if (menuItemRepository is null || !existing.ParentMenuItemIdOverride.HasValue)
        {
            return false;
        }

        var baseParentById = await LoadBaseParentMapAsync(menuItemRepository, ct);
        var targetAdminId = existing.Scope == MenuOverrideScope.User ? existing.AdminId : null;
        var rawOverrides = (
            await overrideRepository.GetResolvedOverridesAsync(targetAdminId, existing.TenantId, ct)
        ) ?? [];

        var remainingOverrides = rawOverrides.Where(o => o.Id != existing.Id).ToList();
        if (HasAnyCycle(BuildParentMap(baseParentById, remainingOverrides)))
        {
            return true;
        }

        if (existing.Scope == MenuOverrideScope.Tenant && existing.TenantId.HasValue)
        {
            var tenantOverrides = remainingOverrides
                .Where(o => o.Scope == MenuOverrideScope.Tenant)
                .ToList();
            return await WouldAffectAnyTenantUserAsync(
                baseParentById,
                overrideRepository,
                tenantOverrides,
                existing.TenantId.Value,
                ct
            );
        }

        return false;
    }

    private static async Task<bool> WouldAffectAnyTenantUserAsync(
        IReadOnlyDictionary<Guid, Guid?> baseParentById,
        ITenantMenuOverrideRepository overrideRepository,
        IReadOnlyList<TenantMenuOverride> tenantOverrides,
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
            if (HasAnyCycle(BuildParentMap(baseParentById, tenantOverrides.Concat(adminGroup))))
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

    internal static bool HasAnyCycle(IReadOnlyDictionary<Guid, Guid?> parentMap)
    {
        // Iterative 3-color DFS (0 = unvisited, 1 = visiting, 2 = verified acyclic)
        // supports arbitrarily deep acyclic hierarchies without artificial depth caps.
        var state = new Dictionary<Guid, int>(parentMap.Count);
        foreach (var startId in parentMap.Keys)
        {
            if (state.GetValueOrDefault(startId) != 0)
            {
                continue;
            }

            var path = new List<Guid>();
            Guid? cursor = startId;
            while (cursor.HasValue && cursor.Value != Guid.Empty)
            {
                var current = cursor.Value;
                var currentState = state.GetValueOrDefault(current);
                if (currentState == 1)
                {
                    return true;
                }

                if (currentState == 2)
                {
                    break;
                }

                state[current] = 1;
                path.Add(current);
                cursor = parentMap.TryGetValue(current, out var nextParent) ? nextParent : null;
            }

            foreach (var node in path)
            {
                state[node] = 2;
            }
        }

        return false;
    }
}
