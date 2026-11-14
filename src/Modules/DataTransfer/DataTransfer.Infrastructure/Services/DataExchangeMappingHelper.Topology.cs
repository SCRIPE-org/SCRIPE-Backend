using Core.Application.DataExchange;

namespace DataTransfer.Infrastructure.Services;

internal static partial class DataExchangeMappingHelper
{
    /// <summary>
    /// Topologically orders multi-sheet import items so parent entities precede dependent child entities.
    /// </summary>
    public static IReadOnlyList<TItem> TopologicalSortSheets<TItem>(
        IReadOnlyList<TItem> items,
        Func<TItem, string> getEntityKey,
        IReadOnlyDictionary<string, DataExchangeEntityDescriptor> descriptors
    )
    {
        var selectedKeys = items
            .Select(getEntityKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var remaining = items.ToList();
        var emittedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ordered = new List<TItem>(items.Count);

        while (remaining.Count > 0)
        {
            var progressed = false;
            for (var i = 0; i < remaining.Count; i++)
            {
                var candidate = remaining[i];
                var key = getEntityKey(candidate);
                descriptors.TryGetValue(key, out var desc);
                var parents = desc?.ParentEntityKeys ?? [];

                var blocked = parents.Any(p =>
                    !string.Equals(p, key, StringComparison.OrdinalIgnoreCase)
                    && selectedKeys.Contains(p)
                    && !emittedKeys.Contains(p)
                );

                if (!blocked)
                {
                    ordered.Add(candidate);
                    emittedKeys.Add(key);
                    remaining.RemoveAt(i);
                    progressed = true;
                    break;
                }
            }

            if (!progressed)
            {
                ordered.AddRange(remaining);
                break;
            }
        }

        return ordered;
    }
}
