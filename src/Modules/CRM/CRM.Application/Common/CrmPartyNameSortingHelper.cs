using System.Linq.Expressions;
using Core.Application.Abstractions.Crm;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Common;

/// <summary>
/// Resolves CRM list paging and cross-module PartyKernel legal-name sorting for Accounts and Contacts
/// while preserving SQL-native sorting for CRM-owned columns and backward-compatible repository overloads.
/// </summary>
internal static partial class CrmPartyNameSortingHelper
{
    private const int BatchPageSize = 100;
    private const int MaxBufferedRecords = 2000;

    public static async Task<(
        IReadOnlyList<CrmAccountPartyRef> Items,
        int TotalCount,
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>? PreResolvedSummaries
    )> FetchAccountsPageAsync(
        ICrmAccountPartyRefRepository accountRepository,
        ICrmContactDirectoryReadService? partyReadService,
        int page,
        int pageSize,
        Expression<Func<CrmAccountPartyRef, bool>> visibilityPredicate,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedPartyIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct,
        bool includeTierInSearch = true,
        bool includeNotesInSearch = true,
        bool includeCurrencyInSearch = true
    )
    {
        var normalizedKey = sortBy?.Trim().ToLowerInvariant();
        var restrictCrmSearch =
            !string.IsNullOrWhiteSpace(search)
            && (!includeTierInSearch || !includeNotesInSearch || !includeCurrencyInSearch);

        if (normalizedKey is "partylegalnameen" or "partylegalnamear")
        {
            var (items, totalCount, summaries) = await CollectAndSortByPartyNameAsync(
                page,
                pageSize,
                preferArabic: normalizedKey == "partylegalnamear",
                sortDirection: sortDirection,
                fetchBatchAsync: (batchPage, batchSize, token) =>
                    restrictCrmSearch
                        ? accountRepository.GetPagedMatchingPartyIdsAsync(
                            batchPage,
                            batchSize,
                            visibilityPredicate,
                            search,
                            tierCode,
                            matchedPartyIds,
                            null,
                            null,
                            includeTierInSearch,
                            includeNotesInSearch,
                            includeCurrencyInSearch,
                            token
                        )
                    : matchedPartyIds is { Count: > 0 }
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

        var (pagedItems, count) =
            restrictCrmSearch
                ? await accountRepository.GetPagedMatchingPartyIdsAsync(
                    page,
                    pageSize,
                    visibilityPredicate,
                    search,
                    tierCode,
                    matchedPartyIds,
                    sortBy,
                    sortDirection,
                    includeTierInSearch,
                    includeNotesInSearch,
                    includeCurrencyInSearch,
                    ct
                )
            : matchedPartyIds is { Count: > 0 }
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
        ICrmContactDirectoryReadService? partyReadService,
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
}
