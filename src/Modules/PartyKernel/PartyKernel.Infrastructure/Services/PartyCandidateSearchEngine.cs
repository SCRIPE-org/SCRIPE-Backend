using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Multi-token, n-gram, and fuzzy Party search engine backing <see cref="CrmPartyReadService"/>.
/// </summary>
internal static partial class PartyCandidateSearchEngine
{
    public static PartyType? ParsePartyKind(string? partyKind)
    {
        if (string.Equals(partyKind, "Person", StringComparison.OrdinalIgnoreCase))
            return PartyType.Person;
        if (string.Equals(partyKind, "Organization", StringComparison.OrdinalIgnoreCase))
            return PartyType.Organization;
        return null;
    }

    public static async Task<IReadOnlyList<CrmPartyMaskedSummaryDto>> FindCandidatePartiesAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        string searchTerm,
        string? partyKind,
        bool includeEmail,
        bool includePhone,
        CancellationToken cancellationToken
    )
    {
        var kindFilter = ParsePartyKind(partyKind);
        var baseQuery = dbContext
            .Parties.AsNoTracking()
            .Where(p => p.TenantId == tenantId && !p.IsDeleted && p.IsActive);

        if (kindFilter.HasValue)
            baseQuery = baseQuery.Where(p => p.Type == kindFilter.Value);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var matchedIds = await SearchPartyIdsAsync(
                dbContext,
                tenantId,
                searchTerm,
                partyKind,
                includeDisplayName: true,
                includeEmail: includeEmail,
                includePhone: includePhone,
                maxResults: 50,
                cancellationToken
            );
            if (matchedIds.Count == 0)
                return [];

            var matched = await baseQuery
                .Where(p => matchedIds.Contains(p.Id))
                .OrderBy(p => p.DisplayName)
                .Take(50)
                .ToListAsync(cancellationToken);

            return await PartySummaryBatchHydrator.HydrateSummariesAsync(
                dbContext,
                matched,
                tenantId,
                cancellationToken
            );
        }

        var defaults = await baseQuery
            .OrderBy(p => p.DisplayName)
            .Take(50)
            .ToListAsync(cancellationToken);
        return await PartySummaryBatchHydrator.HydrateSummariesAsync(
            dbContext,
            defaults,
            tenantId,
            cancellationToken
        );
    }

    public static async Task<IReadOnlyList<Guid>> SearchPartyIdsAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        string searchTerm,
        string? partyKind,
        bool includeDisplayName,
        bool includeEmail,
        bool includePhone,
        int maxResults,
        CancellationToken cancellationToken
    )
    {
        if (
            string.IsNullOrWhiteSpace(searchTerm)
            || (!includeDisplayName && !includeEmail && !includePhone)
            || maxResults <= 0
        )
            return [];

        var term = searchTerm.Trim();
        var take = Math.Clamp(maxResults, 1, 10_000);
        var kindFilter = ParsePartyKind(partyKind);
        var candidateIds = new HashSet<Guid>();

        if (includeDisplayName)
        {
            await AppendNGramMatchesAsync(
                dbContext,
                tenantId,
                kindFilter,
                term,
                take,
                candidateIds,
                cancellationToken
            );
            await AppendLikeMatchesAsync(
                dbContext,
                tenantId,
                kindFilter,
                term,
                take,
                candidateIds,
                cancellationToken
            );
            await AppendFuzzySliceMatchesAsync(
                dbContext,
                tenantId,
                kindFilter,
                term,
                take,
                candidateIds,
                cancellationToken
            );
        }

        await PartyContactPointSearchHelper.AppendContactPointMatchesAsync(
            dbContext,
            tenantId,
            kindFilter,
            term,
            includeEmail,
            includePhone,
            take,
            candidateIds,
            cancellationToken
        );

        return candidateIds.Take(take).ToList();
    }
}
