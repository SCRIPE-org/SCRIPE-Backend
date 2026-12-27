using Core.Application.Abstractions.Crm;

namespace CRM.Application.Common;

/// <summary>
/// Batched Contacts legal-name collection and deterministic sorting helpers for <see cref="CrmContactNameSortingHelper"/>.
/// </summary>
internal static partial class CrmContactNameSortingHelper
{
    private static async Task<(
        IReadOnlyList<T> Items,
        int TotalCount,
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> Summaries
    )> CollectAndSortByContactNameAsync<T>(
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
        Func<T, Guid> canonicalContactIdSelector,
        Func<T, Guid> idSelector,
        ICrmContactDirectoryReadService? contactReadService,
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

        var canonicalContactIds = buffered
            .Select(canonicalContactIdSelector)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> summaries =
            new Dictionary<Guid, CrmContactMaskedSummaryDto>();
        if (canonicalContactIds.Count > 0)
        {
            try
            {
                summaries = await CrmDisplayNameResolutionHelper.BatchResolveContactsAsync(
                    contactReadService,
                    canonicalContactIds,
                    ct
                );
            }
            catch
            {
                // Graceful fallback if Contacts service is unavailable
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
                    x => ResolveContactName(summaries, canonicalContactIdSelector(x), preferArabic),
                    StringComparer.OrdinalIgnoreCase
                )
                .ThenBy(idSelector)
            : buffered
                .OrderBy(
                    x => ResolveContactName(summaries, canonicalContactIdSelector(x), preferArabic),
                    StringComparer.OrdinalIgnoreCase
                )
                .ThenBy(idSelector);

        var paged = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return (paged, totalCount, summaries);
    }

    private static string ResolveContactName(
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto> summaries,
        Guid canonicalContactId,
        bool preferArabic
    )
    {
        if (canonicalContactId == Guid.Empty || !summaries.TryGetValue(canonicalContactId, out var summary))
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
