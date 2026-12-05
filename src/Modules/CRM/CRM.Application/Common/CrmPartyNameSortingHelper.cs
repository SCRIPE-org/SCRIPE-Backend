using System.Linq.Expressions;
using Core.Application.Abstractions.Crm;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Common;

/// <summary>
/// Resolves CRM list paging and cross-module PartyKernel legal-name sorting for Accounts and Contacts
/// while preserving SQL-native sorting for CRM-owned columns and backward-compatible repository overloads.
/// </summary>
internal static class CrmPartyNameSortingHelper
{
    private const int BatchPageSize = 100;
    private const int MaxBufferedRecords = 2000;

    public static async Task<(
        IReadOnlyList<CrmAccountPartyRef> Items,
        int TotalCount,
        IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>? PreResolvedSummaries
    )> FetchAccountsPageAsync(
        ICrmAccountPartyRefRepository accountRepository,
        ICrmPartyReadService? partyReadService,
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>> visibilityPredicate,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedPartyIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        var normalizedKey = sortBy?.Trim().ToLowerInvariant();
        if (normalizedKey is "partylegalnameen" or "partylegalnamear")
        {
            var (items, totalCount, summaries) = await CollectAndSortByPartyNameAsync(
                page,
                pageSize,
                preferArabic: normalizedKey == "partylegalnamear",
                sortDirection: sortDirection,
                fetchBatchAsync: (batchPage, batchSize, token) =>
                    matchedPartyIds is { Count: > 0 }
                        ? accountRepository.GetPagedMatchingPartyIdsAsync(
                            batchPage,
                            batchSize,
                            visibilityPredicate,
                            search,
                            tierCode,
                            matchedPartyIds,
                            token
                        )
                        : accountRepository.GetPagedAsync(
                            batchPage,
                            batchSize,
                            visibilityPredicate,
                            search,
                            tierCode,
                            token
                        ),
                partyIdSelector: a => a.PartyId,
                idSelector: a => a.Id,
                partyReadService: partyReadService,
                ct: ct
            );
            return (items, totalCount, summaries);
        }

        var hasSortParams =
            !string.IsNullOrWhiteSpace(sortBy) || !string.IsNullOrWhiteSpace(sortDirection);

        var (pagedItems, count) = matchedPartyIds is { Count: > 0 }
            ? (
                hasSortParams
                    ? await accountRepository.GetPagedMatchingPartyIdsAsync(
                        page,
                        pageSize,
                        visibilityPredicate,
                        search,
                        tierCode,
                        matchedPartyIds,
                        sortBy,
                        sortDirection,
                        ct
                    )
                    : await accountRepository.GetPagedMatchingPartyIdsAsync(
                        page,
                        pageSize,
                        visibilityPredicate,
                        search,
                        tierCode,
                        matchedPartyIds,
                        ct
                    )
            )
            : (
                hasSortParams
                    ? await accountRepository.GetPagedAsync(
                        page,
                        pageSize,
                        visibilityPredicate,
                        search,
                        tierCode,
                        sortBy,
                        sortDirection,
                        ct
                    )
                    : await accountRepository.GetPagedAsync(
                        page,
                        pageSize,
                        visibilityPredicate,
                        search,
                        tierCode,
                        ct
                    )
            );

        return (pagedItems, count, null);
    }

    public static async Task<(
        IReadOnlyList<CrmContactPartyRef> Items,
        int TotalCount
    )> FetchContactsPageAsync(
        ICrmContactPartyRefRepository contactRepository,
        ICrmPartyReadService? partyReadService,
        int page,
        int pageSize,
        Expression<Func<CrmContactPartyRef, bool>> visibilityPredicate,
        string? search,
        Guid? primaryAccountId,
        IReadOnlyCollection<Guid>? matchedPartyIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        var normalizedKey = sortBy?.Trim().ToLowerInvariant();
        if (normalizedKey is "personlegalnameen" or "personlegalnamear")
        {
            var (items, totalCount, _) = await CollectAndSortByPartyNameAsync(
                page,
                pageSize,
                preferArabic: normalizedKey == "personlegalnamear",
                sortDirection: sortDirection,
                fetchBatchAsync: (batchPage, batchSize, token) =>
                    matchedPartyIds is { Count: > 0 }
                        ? contactRepository.GetPagedMatchingPartyIdsAsync(
                            batchPage,
                            batchSize,
                            visibilityPredicate,
                            search,
                            primaryAccountId,
                            matchedPartyIds,
                            token
                        )
                        : contactRepository.GetPagedAsync(
                            batchPage,
                            batchSize,
                            visibilityPredicate,
                            search,
                            primaryAccountId,
                            token
                        ),
                partyIdSelector: c => c.PersonPartyId,
                idSelector: c => c.Id,
                partyReadService: partyReadService,
                ct: ct
            );
            return (items, totalCount);
        }

        var hasSortParams =
            !string.IsNullOrWhiteSpace(sortBy) || !string.IsNullOrWhiteSpace(sortDirection);

        return matchedPartyIds is { Count: > 0 }
            ? (
                hasSortParams
                    ? await contactRepository.GetPagedMatchingPartyIdsAsync(
                        page,
                        pageSize,
                        visibilityPredicate,
                        search,
                        primaryAccountId,
                        matchedPartyIds,
                        sortBy,
                        sortDirection,
                        ct
                    )
                    : await contactRepository.GetPagedMatchingPartyIdsAsync(
                        page,
                        pageSize,
                        visibilityPredicate,
                        search,
                        primaryAccountId,
                        matchedPartyIds,
                        ct
                    )
            )
            : (
                hasSortParams
                    ? await contactRepository.GetPagedAsync(
                        page,
                        pageSize,
                        visibilityPredicate,
                        search,
                        primaryAccountId,
                        sortBy,
                        sortDirection,
                        ct
                    )
                    : await contactRepository.GetPagedAsync(
                        page,
                        pageSize,
                        visibilityPredicate,
                        search,
                        primaryAccountId,
                        ct
                    )
            );
    }

    private static async Task<(
        IReadOnlyList<T> Items,
        int TotalCount,
        IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto> Summaries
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
        ICrmPartyReadService? partyReadService,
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

        IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto> summaries =
            new Dictionary<Guid, CrmPartyMaskedSummaryDto>();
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
        IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto> summaries,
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
