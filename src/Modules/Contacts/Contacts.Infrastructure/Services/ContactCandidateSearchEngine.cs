using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Multi-token, n-gram, and fuzzy Contact search engine backing <see cref="CrmContactDirectoryReadService"/>.
/// </summary>
internal static partial class ContactCandidateSearchEngine
{
    public static ContactType? ParseContactKind(string? contactKind)
    {
        if (string.Equals(contactKind, "Person", StringComparison.OrdinalIgnoreCase))
            return ContactType.Person;
        if (string.Equals(contactKind, "Organization", StringComparison.OrdinalIgnoreCase))
            return ContactType.Organization;
        return null;
    }

    public static async Task<IReadOnlyList<CrmContactMaskedSummaryDto>> FindCandidateContactsAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        string searchTerm,
        string? contactKind,
        bool includeEmail,
        bool includePhone,
        CancellationToken cancellationToken
    )
    {
        var kindFilter = ParseContactKind(contactKind);
        var baseQuery = dbContext
            .Contacts.AsNoTracking()
            .Where(p => p.TenantId == tenantId && !p.IsDeleted && p.IsActive);

        if (kindFilter.HasValue)
            baseQuery = baseQuery.Where(p => p.Type == kindFilter.Value);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            var matchedIds = await SearchContactIdsAsync(
                dbContext,
                tenantId,
                searchTerm,
                contactKind,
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

            return await ContactSummaryBatchHydrator.HydrateSummariesAsync(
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
        return await ContactSummaryBatchHydrator.HydrateSummariesAsync(
            dbContext,
            defaults,
            tenantId,
            cancellationToken
        );
    }

    public static async Task<IReadOnlyList<Guid>> SearchContactIdsAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        string searchTerm,
        string? contactKind,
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
        var kindFilter = ParseContactKind(contactKind);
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

        await ContactPointSearchHelper.AppendContactPointMatchesAsync(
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
