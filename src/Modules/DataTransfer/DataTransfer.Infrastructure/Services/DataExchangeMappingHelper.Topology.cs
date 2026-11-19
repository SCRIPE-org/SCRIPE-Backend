using Core.Application.Common;
using Core.Application.DataExchange;

namespace DataTransfer.Infrastructure.Services;

internal static partial class DataExchangeMappingHelper
{
    private const string SheetReferencePrefix = "@sheet:";

    /// <summary>
    /// Topologically orders multi-sheet import items so parent entities precede dependent child entities,
    /// returning a validation failure on circular dependencies or missing explicit <c>@sheet:</c> parent references.
    /// </summary>
    public static Result<IReadOnlyList<TItem>> TryTopologicalSortSheets<TItem>(
        IReadOnlyList<TItem> items,
        Func<TItem, string> getEntityKey,
        IReadOnlyDictionary<string, DataExchangeEntityDescriptor> descriptors,
        Func<TItem, string>? getSheetName = null,
        Func<TItem, IEnumerable<DataExchangeColumnMapping>>? getMappings = null
    )
    {
        if (items.Count <= 1 && getMappings is null)
            return Result.Success<IReadOnlyList<TItem>>(items.ToList());

        var entityIndices = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        var sheetNameIndices = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < items.Count; i++)
        {
            var entityKey = getEntityKey(items[i]);
            if (!entityIndices.TryGetValue(entityKey, out var eList))
            {
                eList = [];
                entityIndices[entityKey] = eList;
            }
            eList.Add(i);

            if (getSheetName is not null)
            {
                var sheetName = getSheetName(items[i]);
                if (!string.IsNullOrWhiteSpace(sheetName))
                {
                    var trimmedSheet = sheetName.Trim();
                    if (!sheetNameIndices.TryGetValue(trimmedSheet, out var sList))
                    {
                        sList = [];
                        sheetNameIndices[trimmedSheet] = sList;
                    }
                    sList.Add(i);
                }
            }
        }

        var inDegree = new int[items.Count];
        var dependents = new List<int>[items.Count];
        var edgeSet = new HashSet<(int ParentIndex, int ChildIndex)>();
        for (var i = 0; i < items.Count; i++)
            dependents[i] = [];

        void AddEdge(int parentIdx, int childIdx)
        {
            if (parentIdx == childIdx)
                return;
            if (edgeSet.Add((parentIdx, childIdx)))
            {
                dependents[parentIdx].Add(childIdx);
                inDegree[childIdx]++;
            }
        }

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var key = getEntityKey(item);
            var sheetLabel = getSheetName is not null ? getSheetName(item) : key;

            if (descriptors.TryGetValue(key, out var desc))
            {
                foreach (var parentKey in desc.ParentEntityKeys)
                {
                    if (
                        !string.Equals(parentKey, key, StringComparison.OrdinalIgnoreCase)
                        && entityIndices.TryGetValue(parentKey, out var parentNodes)
                    )
                    {
                        foreach (var parentIdx in parentNodes)
                            AddEdge(parentIdx, i);
                    }
                }
            }

            if (getMappings is not null)
            {
                foreach (var mapping in getMappings(item))
                {
                    var refToken =
                        ExtractSheetReferenceToken(mapping.SourceColumnHeader)
                        ?? ExtractSheetReferenceToken(mapping.ResolveByField);

                    if (refToken is null)
                        continue;

                    if (refToken.Length == 0)
                    {
                        return Result.Failure<IReadOnlyList<TItem>>(
                            Error.Validation(
                                "DATA_EXCHANGE_MISSING_PARENT_SHEET",
                                $"Sheet '{sheetLabel}' ({key}) contains an empty '@sheet:' parent reference."
                            )
                        );
                    }

                    List<int>? targetNodes = null;
                    if (entityIndices.TryGetValue(refToken, out var byEntity))
                        targetNodes = byEntity;
                    else if (sheetNameIndices.TryGetValue(refToken, out var bySheet))
                        targetNodes = bySheet;

                    if (targetNodes is null || targetNodes.Count == 0)
                    {
                        return Result.Failure<IReadOnlyList<TItem>>(
                            Error.Validation(
                                "DATA_EXCHANGE_MISSING_PARENT_SHEET",
                                $"Sheet '{sheetLabel}' ({key}) references '@sheet:{refToken}', which is missing from the workbook."
                            )
                        );
                    }

                    foreach (var parentIdx in targetNodes)
                    {
                        if (parentIdx == i)
                        {
                            return Result.Failure<IReadOnlyList<TItem>>(
                                Error.Validation(
                                    "DATA_EXCHANGE_DEPENDENCY_CYCLE",
                                    $"Sheet '{sheetLabel}' ({key}) cannot self-reference '@sheet:{refToken}'."
                                )
                            );
                        }

                        AddEdge(parentIdx, i);
                    }
                }
            }
        }

        // Kahn's algorithm with deterministic lowest-original-index priority queue
        var ready = new SortedSet<int>();
        for (var i = 0; i < items.Count; i++)
        {
            if (inDegree[i] == 0)
                ready.Add(i);
        }

        var ordered = new List<TItem>(items.Count);
        while (ready.Count > 0)
        {
            var next = ready.Min;
            ready.Remove(next);
            ordered.Add(items[next]);

            foreach (var child in dependents[next])
            {
                inDegree[child]--;
                if (inDegree[child] == 0)
                    ready.Add(child);
            }
        }

        if (ordered.Count < items.Count)
        {
            var cycleKeys = Enumerable
                .Range(0, items.Count)
                .Where(i => inDegree[i] > 0)
                .Select(i => getEntityKey(items[i]))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return Result.Failure<IReadOnlyList<TItem>>(
                Error.Validation(
                    "DATA_EXCHANGE_DEPENDENCY_CYCLE",
                    $"Circular parent dependency detected among sheets: {string.Join(" -> ", cycleKeys)}."
                )
            );
        }

        return Result.Success<IReadOnlyList<TItem>>(ordered);
    }

    /// <summary>
    /// Topologically orders multi-sheet import items so parent entities precede dependent child entities.
    /// </summary>
    public static IReadOnlyList<TItem> TopologicalSortSheets<TItem>(
        IReadOnlyList<TItem> items,
        Func<TItem, string> getEntityKey,
        IReadOnlyDictionary<string, DataExchangeEntityDescriptor> descriptors
    )
    {
        var result = TryTopologicalSortSheets(items, getEntityKey, descriptors);
        return result.IsSuccess
            ? result.Value
            : throw new InvalidOperationException(result.Error.Message);
    }

    private static string? ExtractSheetReferenceToken(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return null;

        var trimmed = rawValue.Trim();
        if (!trimmed.StartsWith(SheetReferencePrefix, StringComparison.OrdinalIgnoreCase))
            return null;

        var remainder = trimmed[SheetReferencePrefix.Length..].Trim();
        if (remainder.Length == 0)
            return string.Empty;

        var sepIdx = remainder.IndexOfAny([':', '/']);
        return (sepIdx >= 0 ? remainder[..sepIdx] : remainder).Trim();
    }
}
