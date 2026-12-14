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

    public static async Task<bool> WouldCreateParentCycleAsync(
        IMenuItemRepository menuItemRepository,
        ITenantMenuOverrideRepository overrideRepository,
        Guid menuItemId,
        Guid? proposedParentOverride,
        Guid? adminId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var activeItems = (await menuItemRepository.GetAllActiveAsync(ct)) ?? [];
        var baseParentById = new Dictionary<Guid, Guid?>(activeItems.Count + 8);
        var parentMap = new Dictionary<Guid, Guid?>(activeItems.Count + 8);
        foreach (var item in activeItems)
        {
            baseParentById[item.Id] = item.ParentMenuItemId;
            parentMap[item.Id] = item.ParentMenuItemId;
        }

        var rawOverrides = await overrideRepository.GetResolvedOverridesAsync(
            adminId,
            tenantId,
            ct
        );
        foreach (var ov in ResolveEffectiveByMenuItem(rawOverrides).Values)
        {
            if (ov.MenuItemId == menuItemId)
            {
                continue;
            }

            if (ov.ParentMenuItemIdOverride.HasValue)
            {
                parentMap[ov.MenuItemId] =
                    ov.ParentMenuItemIdOverride.Value == Guid.Empty
                        ? null
                        : ov.ParentMenuItemIdOverride.Value;
            }
        }

        var nextParentForItem = proposedParentOverride switch
        {
            null => baseParentById.TryGetValue(menuItemId, out var baseParent) ? baseParent : null,
            var p when p == Guid.Empty => (Guid?)null,
            var p => p,
        };
        parentMap[menuItemId] = nextParentForItem;

        var visited = new HashSet<Guid> { menuItemId };
        var cursor = nextParentForItem;
        var depth = 0;

        while (cursor.HasValue && cursor.Value != Guid.Empty)
        {
            if (!visited.Add(cursor.Value) || ++depth > 32)
            {
                return true;
            }

            cursor = parentMap.TryGetValue(cursor.Value, out var nextParent) ? nextParent : null;
        }

        return false;
    }
}
