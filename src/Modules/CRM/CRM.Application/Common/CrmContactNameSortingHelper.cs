using System.Linq.Expressions;
using Core.Application.Abstractions.Crm;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Common;

/// <summary>
/// Resolves CRM list paging and cross-module Contacts legal-name sorting for Accounts and Contacts
/// while preserving SQL-native sorting for CRM-owned columns and backward-compatible repository overloads.
/// </summary>
internal static partial class CrmContactNameSortingHelper
{
    private const int BatchPageSize = 100;
    private const int MaxBufferedRecords = 2000;

    public static async Task<(
        IReadOnlyList<CrmAccountContactRef> Items,
        int TotalCount,
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>? PreResolvedSummaries
    )> FetchAccountsPageAsync(
        ICrmAccountContactRefRepository accountRepository,
        ICrmContactDirectoryReadService? contactReadService,
        int page,
        int pageSize,
        Expression<Func<CrmAccountContactRef, bool>> visibilityPredicate,
        string? search,
        string? tierCode,
        IReadOnlyCollection<Guid>? matchedContactIds,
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

        if (normalizedKey is "contactlegalnameen" or "contactlegalnamear")
        {
            var (items, totalCount, summaries) = await CollectAndSortByContactNameAsync(
                page,
                pageSize,
                preferArabic: normalizedKey == "contactlegalnamear",
                sortDirection: sortDirection,
                fetchBatchAsync: (batchPage, batchSize, token) =>
                    restrictCrmSearch
                        ? accountRepository.GetPagedMatchingContactIdsAsync(
                            batchPage,
                            batchSize,
                            visibilityPredicate,
                            search,
                            tierCode,
                            matchedContactIds,
                            null,
                            null,
                            includeTierInSearch,
                            includeNotesInSearch,
                            includeCurrencyInSearch,
                            token
                        )
                    : matchedContactIds is { Count: > 0 }
                        ? accountRepository.GetPagedMatchingContactIdsAsync(
                            batchPage,
                            batchSize,
                            visibilityPredicate,
                            search,
                            tierCode,
                            matchedContactIds,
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
                canonicalContactIdSelector: a => a.CanonicalContactId,
                idSelector: a => a.Id,
                contactReadService: contactReadService,
                ct: ct
            );
            return (items, totalCount, summaries);
        }

        var hasSortParams =
            !string.IsNullOrWhiteSpace(sortBy) || !string.IsNullOrWhiteSpace(sortDirection);

        var (pagedItems, count) =
            restrictCrmSearch
                ? await accountRepository.GetPagedMatchingContactIdsAsync(
                    page,
                    pageSize,
                    visibilityPredicate,
                    search,
                    tierCode,
                    matchedContactIds,
                    sortBy,
                    sortDirection,
                    includeTierInSearch,
                    includeNotesInSearch,
                    includeCurrencyInSearch,
                    ct
                )
            : matchedContactIds is { Count: > 0 }
                ? (
                    hasSortParams
                        ? await accountRepository.GetPagedMatchingContactIdsAsync(
                            page,
                            pageSize,
                            visibilityPredicate,
                            search,
                            tierCode,
                            matchedContactIds,
                            sortBy,
                            sortDirection,
                            ct
                        )
                        : await accountRepository.GetPagedMatchingContactIdsAsync(
                            page,
                            pageSize,
                            visibilityPredicate,
                            search,
                            tierCode,
                            matchedContactIds,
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
        IReadOnlyList<CrmPersonContactRef> Items,
        int TotalCount
    )> FetchContactsPageAsync(
        ICrmPersonContactRefRepository contactRepository,
        ICrmContactDirectoryReadService? contactReadService,
        int page,
        int pageSize,
        Expression<Func<CrmPersonContactRef, bool>> visibilityPredicate,
        string? search,
        Guid? primaryAccountId,
        IReadOnlyCollection<Guid>? matchedContactIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct
    )
    {
        var normalizedKey = sortBy?.Trim().ToLowerInvariant();
        if (normalizedKey is "personlegalnameen" or "personlegalnamear")
        {
            var (items, totalCount, _) = await CollectAndSortByContactNameAsync(
                page,
                pageSize,
                preferArabic: normalizedKey == "personlegalnamear",
                sortDirection: sortDirection,
                fetchBatchAsync: (batchPage, batchSize, token) =>
                    matchedContactIds is { Count: > 0 }
                        ? contactRepository.GetPagedMatchingContactIdsAsync(
                            batchPage,
                            batchSize,
                            visibilityPredicate,
                            search,
                            primaryAccountId,
                            matchedContactIds,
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
                canonicalContactIdSelector: c => c.PersonContactId,
                idSelector: c => c.Id,
                contactReadService: contactReadService,
                ct: ct
            );
            return (items, totalCount);
        }

        var hasSortParams =
            !string.IsNullOrWhiteSpace(sortBy) || !string.IsNullOrWhiteSpace(sortDirection);

        return matchedContactIds is { Count: > 0 }
            ? (
                hasSortParams
                    ? await contactRepository.GetPagedMatchingContactIdsAsync(
                        page,
                        pageSize,
                        visibilityPredicate,
                        search,
                        primaryAccountId,
                        matchedContactIds,
                        sortBy,
                        sortDirection,
                        ct
                    )
                    : await contactRepository.GetPagedMatchingContactIdsAsync(
                        page,
                        pageSize,
                        visibilityPredicate,
                        search,
                        primaryAccountId,
                        matchedContactIds,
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
