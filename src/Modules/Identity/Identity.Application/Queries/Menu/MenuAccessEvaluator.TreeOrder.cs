using Identity.Domain.Entities;

namespace Identity.Application.Queries.Menu;

/// <summary>
/// Canonical sidebar tree ordering helpers for <see cref="MenuAccessEvaluator"/>.
/// Orders evaluated menu items by parent group SortOrder -> child SortOrder -> Slug -> Id,
/// honoring active <see cref="TenantMenuOverride"/> order and parent overrides.
/// </summary>
public sealed partial class MenuAccessEvaluator
{
    private sealed class TreeSortNode
    {
        public required MenuItem Item { get; init; }
        public EvaluatedMenuItem? Evaluated { get; init; }
        public int EffectiveOrder { get; init; }
        public Guid? EffectiveParentId { get; init; }
        public List<TreeSortNode> Children { get; } = [];
    }

    /// <summary>
    /// Orders <paramref name="items"/> in canonical sidebar tree pre-order
    /// (parent group SortOrder -> child SortOrder -> Slug -> Id).
    /// </summary>
    internal static IReadOnlyList<EvaluatedMenuItem> OrderItemsInCanonicalTreeOrder(
        IReadOnlyList<EvaluatedMenuItem> items,
        IReadOnlyDictionary<Guid, TenantMenuOverride>? overrides = null,
        IReadOnlyList<EvaluatedMenuItem>? ancestorLookup = null
    )
    {
        if (items.Count <= 1)
        {
            return items;
        }

        var nodesById = new Dictionary<Guid, TreeSortNode>(items.Count);
        foreach (var evaluated in items)
        {
            if (nodesById.ContainsKey(evaluated.Item.Id))
            {
                continue;
            }

            nodesById[evaluated.Item.Id] = CreateTreeSortNode(evaluated.Item, evaluated, overrides);
        }

        var ancestorItemsById = BuildAncestorItemPool(items, ancestorLookup);
        EnsureStructuralAncestors(nodesById, ancestorItemsById, overrides);

        var roots = new List<TreeSortNode>();
        foreach (var node in nodesById.Values)
        {
            if (
                node.EffectiveParentId is Guid parentId
                && parentId != node.Item.Id
                && nodesById.TryGetValue(parentId, out var parentNode)
            )
            {
                parentNode.Children.Add(node);
            }
            else
            {
                roots.Add(node);
            }
        }

        SortTreeNodes(roots);
        foreach (var node in nodesById.Values)
        {
            if (node.Children.Count > 1)
            {
                SortTreeNodes(node.Children);
            }
        }

        var ordered = new List<EvaluatedMenuItem>(items.Count);
        var visited = new HashSet<Guid>(nodesById.Count);

        foreach (var root in roots)
        {
            VisitPreOrder(root, visited, ordered);
        }

        if (ordered.Count < items.Count)
        {
            var remaining = nodesById
                .Values.Where(n => n.Evaluated is not null && !visited.Contains(n.Item.Id))
                .ToList();
            SortTreeNodes(remaining);
            foreach (var node in remaining)
            {
                VisitPreOrder(node, visited, ordered);
            }
        }

        return ordered;
    }

    private static TreeSortNode CreateTreeSortNode(
        MenuItem item,
        EvaluatedMenuItem? evaluated,
        IReadOnlyDictionary<Guid, TenantMenuOverride>? overrides
    )
    {
        TenantMenuOverride? ov = null;
        overrides?.TryGetValue(item.Id, out ov);

        var effectiveOrder = ov?.OrderOverride ?? item.Order;
        var effectiveParentId = ov?.ParentMenuItemIdOverride is Guid parentOverride
            ? (parentOverride == Guid.Empty ? (Guid?)null : parentOverride)
            : item.ParentMenuItemId;

        return new TreeSortNode
        {
            Item = item,
            Evaluated = evaluated,
            EffectiveOrder = effectiveOrder,
            EffectiveParentId = effectiveParentId,
        };
    }

    private static Dictionary<Guid, MenuItem> BuildAncestorItemPool(
        IReadOnlyList<EvaluatedMenuItem> items,
        IReadOnlyList<EvaluatedMenuItem>? ancestorLookup
    )
    {
        var pool = new Dictionary<Guid, MenuItem>();

        if (ancestorLookup is not null)
        {
            foreach (var entry in ancestorLookup)
            {
                pool.TryAdd(entry.Item.Id, entry.Item);
                AddNavigationParents(entry.Item, pool);
            }
        }

        foreach (var entry in items)
        {
            pool.TryAdd(entry.Item.Id, entry.Item);
            AddNavigationParents(entry.Item, pool);
        }

        return pool;
    }

    private static void AddNavigationParents(MenuItem item, Dictionary<Guid, MenuItem> pool)
    {
        var visited = new HashSet<Guid> { item.Id };
        var current = item.ParentMenuItem;
        while (current is not null && visited.Add(current.Id))
        {
            pool.TryAdd(current.Id, current);
            current = current.ParentMenuItem;
        }
    }

    private static void EnsureStructuralAncestors(
        Dictionary<Guid, TreeSortNode> nodesById,
        Dictionary<Guid, MenuItem> ancestorItemsById,
        IReadOnlyDictionary<Guid, TenantMenuOverride>? overrides
    )
    {
        if (ancestorItemsById.Count == 0)
        {
            return;
        }

        var queue = new Queue<TreeSortNode>(nodesById.Values);
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            if (node.EffectiveParentId is not Guid parentId || nodesById.ContainsKey(parentId))
            {
                continue;
            }

            if (ancestorItemsById.TryGetValue(parentId, out var parentItem))
            {
                var ancestorNode = CreateTreeSortNode(parentItem, evaluated: null, overrides);
                nodesById[parentId] = ancestorNode;
                queue.Enqueue(ancestorNode);
            }
        }
    }

    private static void SortTreeNodes(List<TreeSortNode> nodes)
    {
        nodes.Sort(
            static (a, b) =>
            {
                var orderCmp = a.EffectiveOrder.CompareTo(b.EffectiveOrder);
                if (orderCmp != 0)
                {
                    return orderCmp;
                }

                var slugA = a.Item.Slug ?? string.Empty;
                var slugB = b.Item.Slug ?? string.Empty;
                var slugCmp = StringComparer.OrdinalIgnoreCase.Compare(slugA, slugB);
                if (slugCmp != 0)
                {
                    return slugCmp;
                }

                slugCmp = StringComparer.Ordinal.Compare(slugA, slugB);
                return slugCmp != 0 ? slugCmp : a.Item.Id.CompareTo(b.Item.Id);
            }
        );
    }

    private static void VisitPreOrder(
        TreeSortNode node,
        HashSet<Guid> visited,
        List<EvaluatedMenuItem> ordered
    )
    {
        if (!visited.Add(node.Item.Id))
        {
            return;
        }

        if (node.Evaluated is not null)
        {
            ordered.Add(node.Evaluated);
        }

        foreach (var child in node.Children)
        {
            VisitPreOrder(child, visited, ordered);
        }
    }
}
