using Core.Application.Abstractions.Crm;

namespace CRM.Application.Common;

/// <summary>
/// Batched PartyKernel legal-name collection and deterministic sorting helpers for <see cref="CrmPartyNameSortingHelper"/>.
/// </summary>
internal static partial class CrmPartyNameSortingHelper
{
    private static async Task<(
        IReadOnlyList<T> Items,
        int TotalCount,
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> Summaries
    )> CollectAndSortByPartyNameAsync<T>(
        int page,
        int pageSize,
        bool preferArabic,
        string? sortDirection,
        Func<
            int,
            int,
            CancellationToken,
            Task<(IReadOnlyList<T> Items, int TotalCount)>
        > fetchBatchAsync,
        Func<T, Guid> partyIdSelector,
        Func<T, Guid> idSelector,
        ICrmContactDirectoryReadService? partyReadService,
        CancellationToken ct
    )
    {
        var buffered = new List<T>();
        var totalCount = 0;
        var currentBatchPage = 1;

        while (buffered.Count < MaxBufferedRecords)
        {
            var (batch, count) = await fetchBatchAsync(currentBatchPage, BatchPageSize, ct);
            totalCount = count;
            if (batch.Count == 0)
            {
                break;
            }

            buffered.AddRange(batch);
            if (buffered.Count >= totalCount || batch.Count < BatchPageSize)
            {
                break;
            }

            currentBatchPage++;
        }

        var partyIds = buffered
            .Select(partyIdSelector)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> summaries =
            new Dictionary<Guid, CrmContactMaskedSummaryDto>();
        if (partyIds.Count > 0)
        {
            try
            {
                summaries = await CrmDisplayNameResolutionHelper.BatchResolvePartiesAsync(
                    partyReadService,
                    partyIds,
                    ct
                );
            }
            catch
            {
                // Graceful fallback if PartyKernel service is unavailable
            }
        }

        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );
        var ordered = descending
            ? buffered
                .OrderByDescending(
                    x => ResolvePartyName(summaries, partyIdSelector(x), preferArabic),
                    StringComparer.OrdinalIgnoreCase
                )
                .ThenBy(idSelector)
            : buffered
                .OrderBy(
                    x => ResolvePartyName(summaries, partyIdSelector(x), preferArabic),
                    StringComparer.OrdinalIgnoreCase
                )
                .ThenBy(idSelector);

        var paged = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return (paged, totalCount, summaries);
    }

    private static string ResolvePartyName(
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> summaries,
        Guid partyId,
        bool preferArabic
    )
    {
        if (partyId == Guid.Empty || !summaries.TryGetValue(partyId, out var summary))
        {
            return string.Empty;
        }

        if (preferArabic && !string.IsNullOrWhiteSpace(summary.LegalNameAr))
        {
            return summary.LegalNameAr;
        }

        return summary.LegalNameEn ?? string.Empty;
    }
}
