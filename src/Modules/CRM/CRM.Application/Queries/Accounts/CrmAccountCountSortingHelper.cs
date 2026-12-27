using System.Linq.Expressions;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Accounts;

/// <summary>
/// Sorts commercial CRM Accounts by D4-visibility-scoped linked contact or opportunity counts
/// so callers can never infer hidden colleague records via sort order.
/// </summary>
internal static class CrmAccountCountSortingHelper
{
    private const int BatchPageSize = 100;
    private const int MaxBufferedRecords = 2000;

    public static bool IsCountSortKey(string? sortBy) =>
        sortBy?.Trim().ToLowerInvariant() is "linkedcontactscount" or "activeopportunitiescount";

    public static async Task<(
        IReadOnlyList<CrmAccountContactRef> Items,
        int TotalCount,
        IReadOnlyDictionary<Guid, int>? ContactCounts,
        IReadOnlyDictionary<Guid, int>? OpportunityCounts
    )> FetchSortedByVisibleCountAsync(
        ICrmAccountContactRefRepository accountRepository,
        ICrmPersonContactRefRepository contactRepository,
        ICrmOpportunityRepository opportunityRepository,
        int page,
        int pageSize,
        Expression<Func<CrmAccountContactRef, bool>> visibilityPredicate,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedContactIds,
        Expression<Func<CrmPersonContactRef, bool>> combinedContactFilter,
        Expression<Func<CrmOpportunity, bool>> combinedOppFilter,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct,
        bool includeTierInSearch = true,
        bool includeNotesInSearch = true,
        bool includeCurrencyInSearch = true
    )
    {
        var buffered = new List<CrmAccountContactRef>();
        var totalCount = 0;
        var currentBatchPage = 1;

        var restrictCrmSearchFields =
            !string.IsNullOrWhiteSpace(search)
            && (!includeTierInSearch || !includeNotesInSearch || !includeCurrencyInSearch);

        while (buffered.Count < MaxBufferedRecords)
        {
            var (batch, count) =
                restrictCrmSearchFields
                    ? await accountRepository.GetPagedMatchingContactIdsAsync(
                        currentBatchPage,
                        BatchPageSize,
                        visibilityPredicate,
                        search,
                        tierCode,
                        matchedContactIds,
                        null,
                        null,
                        includeTierInSearch,
                        includeNotesInSearch,
                        includeCurrencyInSearch,
                        ct
                    )
                : matchedContactIds is { Count: > 0 }
                    ? await accountRepository.GetPagedMatchingContactIdsAsync(
                        currentBatchPage,
                        BatchPageSize,
                        visibilityPredicate,
                        search,
                        tierCode,
                        matchedContactIds,
                        ct
                    )
                : await accountRepository.GetPagedAsync(
                    currentBatchPage,
                    BatchPageSize,
                    visibilityPredicate,
                    search,
                    tierCode,
                    ct
                );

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

        var allAccountIds = buffered
            .Select(a => a.Id)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        var normalizedKey = sortBy?.Trim().ToLowerInvariant();
        IReadOnlyDictionary<Guid, int>? contactCounts = null;
        IReadOnlyDictionary<Guid, int>? oppCounts = null;
        IReadOnlyDictionary<Guid, int> sortCounts;

        if (normalizedKey == "linkedcontactscount")
        {
            contactCounts =
                allAccountIds.Count > 0
                    ? await contactRepository.CountByAccountIdsAsync(
                        allAccountIds,
                        combinedContactFilter,
                        ct
                    )
                    : new Dictionary<Guid, int>();
            sortCounts = contactCounts;
        }
        else
        {
            oppCounts =
                allAccountIds.Count > 0
                    ? await opportunityRepository.CountByAccountIdsAsync(
                        allAccountIds,
                        combinedOppFilter,
                        ct
                    )
                    : new Dictionary<Guid, int>();
            sortCounts = oppCounts;
        }

        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        var ordered = descending
            ? buffered.OrderByDescending(a => sortCounts.GetValueOrDefault(a.Id)).ThenBy(a => a.Id)
            : buffered.OrderBy(a => sortCounts.GetValueOrDefault(a.Id)).ThenBy(a => a.Id);

        var paged = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return (paged, totalCount, contactCounts, oppCounts);
    }
}
