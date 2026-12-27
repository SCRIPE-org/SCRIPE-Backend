using Contacts.Application.Abstractions;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Search;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence;

/// <summary>
/// Query-level scope and FLS boundary for Contact's shared EntityLookupRegistry providers.
/// This intentionally uses IgnoreQueryFilters only after restoring the exact resolved scope,
/// soft-delete, active, type-coherence, and root/profile ownership predicates in SQL.
/// </summary>
public sealed class ContactEntityLookupReader(ContactsDbContext context)
    : IContactEntityLookupReader
{
    private const int MaximumFuzzyCandidateCount = 500;

    public Task<int> BackfillAsync(int batchSize, CancellationToken ct = default) =>
        context.BackfillContactLookupSearchTermsAsync(batchSize, ct);

    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        ContactType type,
        EntityLookupRequest request,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        CancellationToken ct = default
    )
    {
        if (!IsUsable(type, visibility))
        {
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);
        }

        var search = string.IsNullOrWhiteSpace(request.Search) ? null : request.Search.Trim();
        return type switch
        {
            ContactType.Person => await SearchPeopleAsync(request, scope, visibility, search, ct),
            ContactType.Organization => await SearchOrganizationsAsync(
                request,
                scope,
                visibility,
                search,
                ct
            ),
            _ => PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize),
        };
    }

    public async Task<EntityLookupRow?> ResolveAsync(
        ContactType type,
        Guid profileId,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        CancellationToken ct = default
    )
    {
        if (profileId == Guid.Empty || !IsUsable(type, visibility))
        {
            return null;
        }

        return type switch
        {
            ContactType.Person => await ResolvePersonAsync(profileId, scope, visibility, ct),
            ContactType.Organization => await ResolveOrganizationAsync(
                profileId,
                scope,
                visibility,
                ct
            ),
            _ => null,
        };
    }

    private async Task<PagedResult<EntityLookupRow>> SearchPeopleAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        string? search,
        CancellationToken ct
    )
    {
        if (search is not null)
            return await SearchPeopleByNameAsync(request, scope, visibility, search, ct);

        var query = CoherentPeople(scope);

        var totalCount = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(person => person.ContactNavigation.CreatedAt)
            .ThenBy(person => person.ContactId)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(person => new PersonProjection(
                person.Id,
                person.TenantId,
                person.ContactNavigation.CreatedAt,
                visibility.DisplayName ? person.ContactNavigation.DisplayName : null,
                visibility.FullName ? person.FullName : null,
                visibility.FirstName ? person.FirstName : null,
                visibility.LastName ? person.LastName : null,
                visibility.GivenName ? person.GivenName : null,
                visibility.MiddleNames ? person.MiddleNames : null,
                visibility.FamilyName ? person.FamilyName : null,
                person.IsActive
            ))
            .ToListAsync(ct);

        var items = rows.Select(row => new EntityLookupRow(
                new EntityLookupItem(
                    row.Id,
                    PersonLabel(row, visibility),
                    Secondary: null,
                    IsActive: row.IsActive
                ),
                row.TenantId
            ))
            .ToList();
        return new PagedResult<EntityLookupRow>(items, totalCount, request.Page, request.PageSize);
    }

    private async Task<PagedResult<EntityLookupRow>> SearchOrganizationsAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        string? search,
        CancellationToken ct
    )
    {
        if (search is not null)
            return await SearchOrganizationsByNameAsync(request, scope, visibility, search, ct);

        var query = CoherentOrganizations(scope);

        var totalCount = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(organization => organization.ContactNavigation.CreatedAt)
            .ThenBy(organization => organization.ContactId)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(organization => new OrganizationProjection(
                organization.Id,
                organization.TenantId,
                organization.ContactNavigation.CreatedAt,
                visibility.DisplayName ? organization.ContactNavigation.DisplayName : null,
                visibility.LegalName ? organization.LegalName : null,
                organization.IsActive
            ))
            .ToListAsync(ct);

        var items = rows.Select(row => new EntityLookupRow(
                new EntityLookupItem(
                    row.Id,
                    FirstName(row.DisplayName, row.LegalName, "Unnamed organization"),
                    Secondary: null,
                    IsActive: row.IsActive
                ),
                row.TenantId
            ))
            .ToList();
        return new PagedResult<EntityLookupRow>(items, totalCount, request.Page, request.PageSize);
    }

    private async Task<PagedResult<EntityLookupRow>> SearchPeopleByNameAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        string search,
        CancellationToken ct
    )
    {
        if (
            !MultilingualSearchNormalizer.TryNormalize(search, out var normalized)
            || normalized.Tokens.Count == 0
        )
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);

        var indexQuery = ApplySearchTermScope(ContactType.Person, scope)
            .Where(term => PersonFieldKeys(visibility).Contains(term.FieldKey));
        var indexedCandidateKeys = await FindCandidateKeysAsync(
            indexQuery,
            ContactLookupSearchCandidateTerms.BuildVersionedQueryTokenTerms(search),
            ct
        );
        var mayHaveMoreResults = indexedCandidateKeys.Count > MaximumFuzzyCandidateCount;
        var candidateKeys = indexedCandidateKeys.Take(MaximumFuzzyCandidateCount).ToArray();
        var candidateIds = candidateKeys
            .Select(candidate => candidate.ContactId)
            .Distinct()
            .ToArray();
        var remaining = MaximumFuzzyCandidateCount - candidateIds.Length;

        // Compatibility path for records written before the additive term index existed, or names
        // too long for the shared normalizer's input budget. The candidate result count is capped;
        // a bounded operator backfill is still required before claiming that fallback database work
        // is independent of the number of unindexed legacy rows.
        var legacy =
            remaining == 0
                ? []
                : await FindUnindexedPeopleAsync(
                    scope,
                    visibility,
                    search,
                    candidateIds,
                    remaining + 1,
                    ct
                );
        if (legacy.Count > remaining)
        {
            mayHaveMoreResults = true;
            legacy.RemoveRange(remaining, legacy.Count - remaining);
        }

        var allCandidateIds = candidateIds
            .Concat(legacy.Select(person => person.Id))
            .Distinct()
            .ToArray();
        var indexedRows =
            allCandidateIds.Length == 0
                ? []
                : await ProjectPeopleByIdsAsync(scope, visibility, allCandidateIds, ct);
        var rows = indexedRows
            .Concat(legacy)
            .GroupBy(row => row.Id)
            .Select(group => group.First())
            .ToArray();

        var ranked = rows.Select(row =>
                TryScorePerson(row, visibility, normalized, out var match)
                    ? new RankedLookupRow(
                        row.Id,
                        row.TenantId,
                        row.CreatedAt,
                        PersonLabel(row, visibility),
                        row.IsActive,
                        match
                    )
                    : null
            )
            .Where(item => item is not null)
            .Select(item => item!)
            .OrderBy(item => item.Match.Kind)
            .ThenByDescending(item => item.Match.Score)
            .ThenByDescending(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .ToArray();

        var totalCount = ranked.Length;
        var offset = ((long)request.Page - 1) * request.PageSize;
        var items =
            offset >= totalCount
                ? Array.Empty<EntityLookupRow>()
                : ranked
                    .Skip((int)offset)
                    .Take(request.PageSize)
                    .Select(item => new EntityLookupRow(
                        new EntityLookupItem(
                            item.Id,
                            item.DisplayName,
                            Secondary: null,
                            IsActive: item.IsActive
                        ),
                        item.TenantId
                    ))
                    .ToArray();

        return new PagedResult<EntityLookupRow>(
            items,
            totalCount,
            request.Page,
            request.PageSize,
            mayHaveMoreResults
        );
    }

    private async Task<PagedResult<EntityLookupRow>> SearchOrganizationsByNameAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        string search,
        CancellationToken ct
    )
    {
        if (
            !MultilingualSearchNormalizer.TryNormalize(search, out var normalized)
            || normalized.Tokens.Count == 0
        )
            return PagedResult<EntityLookupRow>.Empty(request.Page, request.PageSize);

        var indexQuery = ApplySearchTermScope(ContactType.Organization, scope)
            .Where(term => OrganizationFieldKeys(visibility).Contains(term.FieldKey));
        var indexedCandidateKeys = await FindCandidateKeysAsync(
            indexQuery,
            ContactLookupSearchCandidateTerms.BuildVersionedQueryTokenTerms(search),
            ct
        );
        var mayHaveMoreResults = indexedCandidateKeys.Count > MaximumFuzzyCandidateCount;
        var candidateKeys = indexedCandidateKeys.Take(MaximumFuzzyCandidateCount).ToArray();
        var candidateIds = candidateKeys
            .Select(candidate => candidate.ContactId)
            .Distinct()
            .ToArray();
        var remaining = MaximumFuzzyCandidateCount - candidateIds.Length;
        var legacy =
            remaining == 0
                ? []
                : await FindUnindexedOrganizationsAsync(
                    scope,
                    visibility,
                    search,
                    candidateIds,
                    remaining + 1,
                    ct
                );
        if (legacy.Count > remaining)
        {
            mayHaveMoreResults = true;
            legacy.RemoveRange(remaining, legacy.Count - remaining);
        }

        var allCandidateIds = candidateIds
            .Concat(legacy.Select(row => row.Id))
            .Distinct()
            .ToArray();
        var indexedRows =
            allCandidateIds.Length == 0
                ? []
                : await ProjectOrganizationsByIdsAsync(scope, visibility, allCandidateIds, ct);
        var rows = indexedRows
            .Concat(legacy)
            .GroupBy(row => row.Id)
            .Select(group => group.First())
            .ToArray();

        var ranked = rows.Select(row =>
                TryScoreOrganization(row, visibility, normalized, out var match)
                    ? new RankedLookupRow(
                        row.Id,
                        row.TenantId,
                        row.CreatedAt,
                        FirstName(row.DisplayName, row.LegalName, "Unnamed organization"),
                        row.IsActive,
                        match
                    )
                    : null
            )
            .Where(item => item is not null)
            .Select(item => item!)
            .OrderBy(item => item.Match.Kind)
            .ThenByDescending(item => item.Match.Score)
            .ThenByDescending(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .ToArray();

        var totalCount = ranked.Length;
        var offset = ((long)request.Page - 1) * request.PageSize;
        var items =
            offset >= totalCount
                ? Array.Empty<EntityLookupRow>()
                : ranked
                    .Skip((int)offset)
                    .Take(request.PageSize)
                    .Select(item => new EntityLookupRow(
                        new EntityLookupItem(
                            item.Id,
                            item.DisplayName,
                            Secondary: null,
                            IsActive: item.IsActive
                        ),
                        item.TenantId
                    ))
                    .ToArray();

        return new PagedResult<EntityLookupRow>(
            items,
            totalCount,
            request.Page,
            request.PageSize,
            mayHaveMoreResults
        );
    }

    private async Task<List<CandidateKey>> FindCandidateKeysAsync(
        IQueryable<Entities.ContactLookupSearchTerm> termQuery,
        IReadOnlyList<(int Version, IReadOnlyList<string[]> TokenTerms)> profiles,
        CancellationToken ct
    )
    {
        var all = new List<CandidateKey>();
        foreach (var profile in profiles.Where(profile => profile.TokenTerms.Count > 0))
        {
            var version = profile.Version;
            var firstTokenTerms = profile.TokenTerms[0];
            var grouped = termQuery
                .Where(term =>
                    term.ProfileVersion == version && firstTokenTerms.Contains(term.Term)
                )
                .GroupBy(term => new { term.ContactId, term.FieldKey });

            for (var tokenIndex = 1; tokenIndex < profile.TokenTerms.Count; tokenIndex++)
            {
                var tokenTerms = profile.TokenTerms[tokenIndex];
                var tokenMatches = termQuery
                    .Where(term => term.ProfileVersion == version && tokenTerms.Contains(term.Term))
                    .Select(term => new { term.ContactId, term.FieldKey });
                grouped = grouped.Where(group =>
                    tokenMatches.Any(candidate =>
                        candidate.ContactId == group.Key.ContactId
                        && candidate.FieldKey == group.Key.FieldKey
                    )
                );
            }

            var selected = await grouped
                .Select(group => new
                {
                    group.Key.ContactId,
                    group.Key.FieldKey,
                    Overlap = group.Count(),
                })
                .OrderByDescending(candidate => candidate.Overlap)
                .ThenBy(candidate => candidate.ContactId)
                .ThenBy(candidate => candidate.FieldKey)
                .Take(MaximumFuzzyCandidateCount + 1)
                .ToListAsync(ct);
            all.AddRange(
                selected.Select(candidate => new CandidateKey(
                    candidate.ContactId,
                    candidate.FieldKey,
                    candidate.Overlap
                ))
            );
        }

        return all.GroupBy(candidate => new { candidate.ContactId, candidate.FieldKey })
            .Select(group => group.OrderByDescending(candidate => candidate.Overlap).First())
            .OrderByDescending(candidate => candidate.Overlap)
            .ThenBy(candidate => candidate.ContactId)
            .ThenBy(candidate => candidate.FieldKey)
            .Take(MaximumFuzzyCandidateCount + 1)
            .ToList();
    }

    private IQueryable<Entities.ContactLookupSearchTerm> ApplySearchTermScope(
        ContactType type,
        EntityLookupScope scope
    )
    {
        var query = context
            .ContactLookupSearchTerms.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(term => term.ContactType == type);
        if (scope.TenantIds is null)
            return query.Where(term => term.TenantId == null);

        return query.Where(term =>
            term.TenantId.HasValue && scope.TenantIds.Contains(term.TenantId.Value)
        );
    }

    private async Task<List<PersonProjection>> FindUnindexedPeopleAsync(
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        string search,
        Guid[] alreadySelected,
        int take,
        CancellationToken ct
    )
    {
        var query = CoherentPeople(scope)
            .Where(person => !alreadySelected.Contains(person.ContactId));
        query = query.Where(person =>
            !context
                .ContactLookupSearchTerms.IgnoreQueryFilters()
                .Any(term =>
                    term.ContactId == person.ContactId
                    && term.FieldKey == ContactLookupSearchCandidateTerms.IndexedMarkerField
                    && term.ProfileVersion == ContactLookupSearchCandidateTerms.IndexVersion
                )
            && (
                (
                    visibility.DisplayName
                    && (
                        person.ContactNavigation.DisplayName.Contains(search)
                        || person.ContactNavigation.DisplayName.ToLower().Contains(search.ToLower())
                    )
                )
                || (
                    visibility.FullName
                    && person.FullName != null
                    && (
                        person.FullName.Contains(search)
                        || person.FullName.ToLower().Contains(search.ToLower())
                    )
                )
                || (
                    visibility.FirstName
                    && person.FirstName != null
                    && (
                        person.FirstName.Contains(search)
                        || person.FirstName.ToLower().Contains(search.ToLower())
                    )
                )
                || (
                    visibility.LastName
                    && person.LastName != null
                    && (
                        person.LastName.Contains(search)
                        || person.LastName.ToLower().Contains(search.ToLower())
                    )
                )
                || (
                    visibility.GivenName
                    && person.GivenName != null
                    && (
                        person.GivenName.Contains(search)
                        || person.GivenName.ToLower().Contains(search.ToLower())
                    )
                )
                || (
                    visibility.MiddleNames
                    && person.MiddleNames != null
                    && (
                        person.MiddleNames.Contains(search)
                        || person.MiddleNames.ToLower().Contains(search.ToLower())
                    )
                )
                || (
                    visibility.FamilyName
                    && person.FamilyName != null
                    && (
                        person.FamilyName.Contains(search)
                        || person.FamilyName.ToLower().Contains(search.ToLower())
                    )
                )
            )
        );
        return await query
            .OrderByDescending(person => person.ContactNavigation.CreatedAt)
            .ThenBy(person => person.ContactId)
            .Take(take)
            .Select(person => new PersonProjection(
                person.Id,
                person.TenantId,
                person.ContactNavigation.CreatedAt,
                visibility.DisplayName ? person.ContactNavigation.DisplayName : null,
                visibility.FullName ? person.FullName : null,
                visibility.FirstName ? person.FirstName : null,
                visibility.LastName ? person.LastName : null,
                visibility.GivenName ? person.GivenName : null,
                visibility.MiddleNames ? person.MiddleNames : null,
                visibility.FamilyName ? person.FamilyName : null,
                person.IsActive
            ))
            .ToListAsync(ct);
    }

    private async Task<List<OrganizationProjection>> FindUnindexedOrganizationsAsync(
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        string search,
        Guid[] alreadySelected,
        int take,
        CancellationToken ct
    )
    {
        var query = CoherentOrganizations(scope)
            .Where(organization => !alreadySelected.Contains(organization.ContactId));
        query = query.Where(organization =>
            !context
                .ContactLookupSearchTerms.IgnoreQueryFilters()
                .Any(term =>
                    term.ContactId == organization.ContactId
                    && term.FieldKey == ContactLookupSearchCandidateTerms.IndexedMarkerField
                    && term.ProfileVersion == ContactLookupSearchCandidateTerms.IndexVersion
                )
            && (
                (
                    visibility.DisplayName
                    && (
                        organization.ContactNavigation.DisplayName.Contains(search)
                        || organization
                            .ContactNavigation.DisplayName.ToLower()
                            .Contains(search.ToLower())
                    )
                )
                || (
                    visibility.LegalName
                    && (
                        organization.LegalName.Contains(search)
                        || organization.LegalName.ToLower().Contains(search.ToLower())
                    )
                )
            )
        );
        return await query
            .OrderByDescending(organization => organization.ContactNavigation.CreatedAt)
            .ThenBy(organization => organization.ContactId)
            .Take(take)
            .Select(organization => new OrganizationProjection(
                organization.Id,
                organization.TenantId,
                organization.ContactNavigation.CreatedAt,
                visibility.DisplayName ? organization.ContactNavigation.DisplayName : null,
                visibility.LegalName ? organization.LegalName : null,
                organization.IsActive
            ))
            .ToListAsync(ct);
    }

    private async Task<List<PersonProjection>> ProjectPeopleByIdsAsync(
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        Guid[] ids,
        CancellationToken ct
    ) =>
        await CoherentPeople(scope)
            .Where(person => ids.Contains(person.ContactId))
            .Select(person => new PersonProjection(
                person.Id,
                person.TenantId,
                person.ContactNavigation.CreatedAt,
                visibility.DisplayName ? person.ContactNavigation.DisplayName : null,
                visibility.FullName ? person.FullName : null,
                visibility.FirstName ? person.FirstName : null,
                visibility.LastName ? person.LastName : null,
                visibility.GivenName ? person.GivenName : null,
                visibility.MiddleNames ? person.MiddleNames : null,
                visibility.FamilyName ? person.FamilyName : null,
                person.IsActive
            ))
            .ToListAsync(ct);

    private async Task<List<OrganizationProjection>> ProjectOrganizationsByIdsAsync(
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        Guid[] ids,
        CancellationToken ct
    ) =>
        await CoherentOrganizations(scope)
            .Where(organization => ids.Contains(organization.ContactId))
            .Select(organization => new OrganizationProjection(
                organization.Id,
                organization.TenantId,
                organization.ContactNavigation.CreatedAt,
                visibility.DisplayName ? organization.ContactNavigation.DisplayName : null,
                visibility.LegalName ? organization.LegalName : null,
                organization.IsActive
            ))
            .ToListAsync(ct);

    private static string[] PersonFieldKeys(ContactLookupFieldVisibility visibility) =>
        new[]
        {
            visibility.DisplayName ? "display" : null,
            visibility.FullName ? "full" : null,
            visibility.FirstName ? "first" : null,
            visibility.LastName ? "last" : null,
            visibility.GivenName ? "given" : null,
            visibility.MiddleNames ? "middle" : null,
            visibility.FamilyName ? "family" : null,
        }
            .Where(field => field is not null)
            .Select(field => field!)
            .ToArray();

    private static string[] OrganizationFieldKeys(ContactLookupFieldVisibility visibility) =>
        new[] { visibility.DisplayName ? "display" : null, visibility.LegalName ? "legal" : null }
            .Where(field => field is not null)
            .Select(field => field!)
            .ToArray();

    private static bool TryScorePerson(
        PersonProjection person,
        ContactLookupFieldVisibility visibility,
        NormalizedSearchText normalized,
        out MultilingualSearchMatch match
    )
    {
        var hasMatch = false;
        var bestMatch = default(MultilingualSearchMatch);
        foreach (var name in PersonNames(person, visibility))
        {
            if (
                MultilingualSearchNormalizer.TryNormalize(name, out var candidate)
                && MultilingualSearchMatcher.TryMatch(normalized, candidate, out var currentMatch)
                && IsBetterMatch(currentMatch, bestMatch, hasMatch)
            )
            {
                bestMatch = currentMatch;
                hasMatch = true;
            }
        }

        match = bestMatch;
        return hasMatch;
    }

    private static bool TryScoreOrganization(
        OrganizationProjection organization,
        ContactLookupFieldVisibility visibility,
        NormalizedSearchText normalized,
        out MultilingualSearchMatch match
    )
    {
        var hasMatch = false;
        var bestMatch = default(MultilingualSearchMatch);
        foreach (var name in OrganizationNames(organization, visibility))
        {
            if (
                MultilingualSearchNormalizer.TryNormalize(name, out var candidate)
                && MultilingualSearchMatcher.TryMatch(normalized, candidate, out var currentMatch)
                && IsBetterMatch(currentMatch, bestMatch, hasMatch)
            )
            {
                bestMatch = currentMatch;
                hasMatch = true;
            }
        }

        match = bestMatch;
        return hasMatch;
    }

    private static bool IsBetterMatch(
        MultilingualSearchMatch candidate,
        MultilingualSearchMatch currentBest,
        bool hasCurrentBest
    ) =>
        !hasCurrentBest
        || (int)candidate.Kind < (int)currentBest.Kind
        || candidate.Kind == currentBest.Kind && candidate.Score > currentBest.Score;

    private static IEnumerable<string> PersonNames(
        PersonProjection person,
        ContactLookupFieldVisibility visibility
    )
    {
        if (visibility.DisplayName && !string.IsNullOrWhiteSpace(person.DisplayName))
            yield return person.DisplayName;
        if (visibility.FullName && !string.IsNullOrWhiteSpace(person.FullName))
            yield return person.FullName;
        if (visibility.FirstName && !string.IsNullOrWhiteSpace(person.FirstName))
            yield return person.FirstName;
        if (visibility.LastName && !string.IsNullOrWhiteSpace(person.LastName))
            yield return person.LastName;
        if (visibility.GivenName && !string.IsNullOrWhiteSpace(person.GivenName))
            yield return person.GivenName;
        if (visibility.MiddleNames && !string.IsNullOrWhiteSpace(person.MiddleNames))
            yield return person.MiddleNames;
        if (visibility.FamilyName && !string.IsNullOrWhiteSpace(person.FamilyName))
            yield return person.FamilyName;
    }

    private static IEnumerable<string> OrganizationNames(
        OrganizationProjection organization,
        ContactLookupFieldVisibility visibility
    )
    {
        if (visibility.DisplayName && !string.IsNullOrWhiteSpace(organization.DisplayName))
            yield return organization.DisplayName;
        if (visibility.LegalName && !string.IsNullOrWhiteSpace(organization.LegalName))
            yield return organization.LegalName;
    }

    private async Task<EntityLookupRow?> ResolvePersonAsync(
        Guid profileId,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        CancellationToken ct
    )
    {
        var row = await CoherentPeople(scope)
            .Where(person => person.Id == profileId)
            .Select(person => new PersonProjection(
                person.Id,
                person.TenantId,
                person.ContactNavigation.CreatedAt,
                visibility.DisplayName ? person.ContactNavigation.DisplayName : null,
                visibility.FullName ? person.FullName : null,
                visibility.FirstName ? person.FirstName : null,
                visibility.LastName ? person.LastName : null,
                visibility.GivenName ? person.GivenName : null,
                visibility.MiddleNames ? person.MiddleNames : null,
                visibility.FamilyName ? person.FamilyName : null,
                person.IsActive
            ))
            .FirstOrDefaultAsync(ct);

        return row is null
            ? null
            : new EntityLookupRow(
                new EntityLookupItem(
                    row.Id,
                    PersonLabel(row, visibility),
                    Secondary: null,
                    IsActive: row.IsActive
                ),
                row.TenantId
            );
    }

    private async Task<EntityLookupRow?> ResolveOrganizationAsync(
        Guid profileId,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        CancellationToken ct
    )
    {
        var row = await CoherentOrganizations(scope)
            .Where(organization => organization.Id == profileId)
            .Select(organization => new OrganizationProjection(
                organization.Id,
                organization.TenantId,
                organization.ContactNavigation.CreatedAt,
                visibility.DisplayName ? organization.ContactNavigation.DisplayName : null,
                visibility.LegalName ? organization.LegalName : null,
                organization.IsActive
            ))
            .FirstOrDefaultAsync(ct);

        return row is null
            ? null
            : new EntityLookupRow(
                new EntityLookupItem(
                    row.Id,
                    FirstName(row.DisplayName, row.LegalName, "Unnamed organization"),
                    Secondary: null,
                    IsActive: row.IsActive
                ),
                row.TenantId
            );
    }

    private IQueryable<Contacts.Domain.Entities.PersonProfile> CoherentPeople(
        EntityLookupScope scope
    )
    {
        var query = context
            .PersonProfiles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(person =>
                !person.IsDeleted
                && person.IsActive
                && person.ContactNavigation != null
                && !person.ContactNavigation.IsDeleted
                && person.ContactNavigation.IsActive
                && person.ContactNavigation.Type == ContactType.Person
                && person.TenantId == person.ContactNavigation.TenantId
            );
        if (scope.TenantIds is null)
        {
            return query.Where(person => person.ContactNavigation.TenantId == null);
        }

        return query.Where(person =>
            person.ContactNavigation.TenantId.HasValue
            && scope.TenantIds.Contains(person.ContactNavigation.TenantId.Value)
        );
    }

    private IQueryable<Contacts.Domain.Entities.OrganizationProfile> CoherentOrganizations(
        EntityLookupScope scope
    )
    {
        var query = context
            .OrganizationProfiles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(organization =>
                !organization.IsDeleted
                && organization.IsActive
                && organization.ContactNavigation != null
                && !organization.ContactNavigation.IsDeleted
                && organization.ContactNavigation.IsActive
                && organization.ContactNavigation.Type == ContactType.Organization
                && organization.TenantId == organization.ContactNavigation.TenantId
            );
        if (scope.TenantIds is null)
        {
            // Platform-wide scope still means platform-owned records only in the platform ambient
            // context. It never grants tenant enumeration.
            return query.Where(organization => organization.ContactNavigation.TenantId == null);
        }

        return query.Where(organization =>
            organization.ContactNavigation.TenantId.HasValue
            && scope.TenantIds.Contains(organization.ContactNavigation.TenantId.Value)
        );
    }

    private static bool IsUsable(ContactType type, ContactLookupFieldVisibility visibility) =>
        visibility.IsActive
        && (
            type switch
            {
                ContactType.Person => visibility.HasPersonLabel,
                ContactType.Organization => visibility.HasOrganizationLabel,
                _ => false,
            }
        );

    private static string PersonLabel(
        PersonProjection person,
        ContactLookupFieldVisibility visibility
    )
    {
        if (visibility.FullName && !string.IsNullOrWhiteSpace(person.FullName))
            return person.FullName;

        var structured = string.Join(
            ' ',
            new[]
            {
                visibility.GivenName ? person.GivenName : null,
                visibility.MiddleNames ? person.MiddleNames : null,
                visibility.FamilyName ? person.FamilyName : null,
            }.Where(value => !string.IsNullOrWhiteSpace(value))
        );
        if (structured.Length > 0)
            return structured;

        var legacy = string.Join(
            ' ',
            new[]
            {
                visibility.FirstName ? person.FirstName : null,
                visibility.LastName ? person.LastName : null,
            }.Where(value => !string.IsNullOrWhiteSpace(value))
        );
        if (legacy.Length > 0)
            return legacy;

        return FirstName(person.DisplayName, null, "Unnamed person");
    }

    private static string FirstName(string? preferred, string? alternate, string fallback) =>
        !string.IsNullOrWhiteSpace(preferred) ? preferred
        : !string.IsNullOrWhiteSpace(alternate) ? alternate
        : fallback;

    private sealed record PersonProjection(
        Guid Id,
        Guid? TenantId,
        DateTime CreatedAt,
        string? DisplayName,
        string? FullName,
        string? FirstName,
        string? LastName,
        string? GivenName,
        string? MiddleNames,
        string? FamilyName,
        bool IsActive
    );

    public async Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        ContactType type,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        ContactLookupFieldVisibility visibility,
        CancellationToken ct = default
    )
    {
        var result = new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);
        if (!IsUsable(type, visibility) || naturalKeys.Count == 0)
            return result;

        var cleanKeys = naturalKeys
            .Where(k =>
                !string.IsNullOrWhiteSpace(k)
                && !Core.Application.DataExchange.SpreadsheetValueNormalizer.LooksLikeRawGuid(k)
            )
            .Select(k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(200)
            .ToList();

        if (cleanKeys.Count == 0)
            return result;

        var lowered = cleanKeys.Select(k => k.ToLowerInvariant()).ToList();

        var cpQuery = context
            .ContactPoints.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(cp =>
                !cp.IsDeleted
                && cp.IsActive
                && (cp.Type == ContactPointType.Email || cp.Type == ContactPointType.Phone)
                && lowered.Contains(cp.Value.ToLower())
            );
        cpQuery = scope.TenantIds is null
            ? cpQuery.Where(cp => cp.TenantId == null)
            : cpQuery.Where(cp =>
                cp.TenantId.HasValue && scope.TenantIds.Contains(cp.TenantId.Value)
            );

        var cpMatches = await cpQuery.Select(cp => new { cp.ContactId, cp.Value }).ToListAsync(ct);
        var cpContactIds = cpMatches.Select(c => c.ContactId).Distinct().ToArray();

        if (type == ContactType.Person)
        {
            var people = await CoherentPeople(scope)
                .Where(person =>
                    cpContactIds.Contains(person.ContactId)
                    || (
                        visibility.FullName
                        && person.FullName != null
                        && lowered.Contains(person.FullName.ToLower())
                    )
                    || (
                        visibility.DisplayName
                        && lowered.Contains(person.ContactNavigation.DisplayName.ToLower())
                    )
                )
                .Select(person => new
                {
                    person.ContactId,
                    Projection = new PersonProjection(
                        person.Id,
                        person.TenantId,
                        person.ContactNavigation.CreatedAt,
                        visibility.DisplayName ? person.ContactNavigation.DisplayName : null,
                        visibility.FullName ? person.FullName : null,
                        visibility.FirstName ? person.FirstName : null,
                        visibility.LastName ? person.LastName : null,
                        visibility.GivenName ? person.GivenName : null,
                        visibility.MiddleNames ? person.MiddleNames : null,
                        visibility.FamilyName ? person.FamilyName : null,
                        person.IsActive
                    ),
                })
                .ToListAsync(ct);

            foreach (var key in cleanKeys)
            {
                var matchedContactIds = cpMatches
                    .Where(cp => string.Equals(cp.Value, key, StringComparison.OrdinalIgnoreCase))
                    .Select(cp => cp.ContactId)
                    .ToHashSet();

                var found = people.FirstOrDefault(p =>
                    matchedContactIds.Contains(p.ContactId)
                    || (
                        p.Projection.FullName is not null
                        && string.Equals(
                            p.Projection.FullName,
                            key,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    || (
                        p.Projection.DisplayName is not null
                        && string.Equals(
                            p.Projection.DisplayName,
                            key,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                );

                if (found is not null)
                {
                    result[key] = new EntityLookupRow(
                        new EntityLookupItem(
                            found.Projection.Id,
                            PersonLabel(found.Projection, visibility),
                            Secondary: null,
                            IsActive: found.Projection.IsActive
                        ),
                        found.Projection.TenantId
                    );
                }
            }

            return result;
        }

        if (type == ContactType.Organization)
        {
            var orgs = await CoherentOrganizations(scope)
                .Where(organization =>
                    cpContactIds.Contains(organization.ContactId)
                    || (visibility.LegalName && lowered.Contains(organization.LegalName.ToLower()))
                    || (
                        visibility.DisplayName
                        && lowered.Contains(organization.ContactNavigation.DisplayName.ToLower())
                    )
                )
                .Select(organization => new
                {
                    organization.ContactId,
                    Projection = new OrganizationProjection(
                        organization.Id,
                        organization.TenantId,
                        organization.ContactNavigation.CreatedAt,
                        visibility.DisplayName ? organization.ContactNavigation.DisplayName : null,
                        visibility.LegalName ? organization.LegalName : null,
                        organization.IsActive
                    ),
                })
                .ToListAsync(ct);

            foreach (var key in cleanKeys)
            {
                var matchedContactIds = cpMatches
                    .Where(cp => string.Equals(cp.Value, key, StringComparison.OrdinalIgnoreCase))
                    .Select(cp => cp.ContactId)
                    .ToHashSet();

                var found = orgs.FirstOrDefault(o =>
                    matchedContactIds.Contains(o.ContactId)
                    || (
                        o.Projection.LegalName is not null
                        && string.Equals(
                            o.Projection.LegalName,
                            key,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    || (
                        o.Projection.DisplayName is not null
                        && string.Equals(
                            o.Projection.DisplayName,
                            key,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                );

                if (found is not null)
                {
                    result[key] = new EntityLookupRow(
                        new EntityLookupItem(
                            found.Projection.Id,
                            FirstName(
                                found.Projection.DisplayName,
                                found.Projection.LegalName,
                                "Unnamed organization"
                            ),
                            Secondary: null,
                            IsActive: found.Projection.IsActive
                        ),
                        found.Projection.TenantId
                    );
                }
            }
        }

        return result;
    }

    private sealed record OrganizationProjection(
        Guid Id,
        Guid? TenantId,
        DateTime CreatedAt,
        string? DisplayName,
        string? LegalName,
        bool IsActive
    );

    private sealed record CandidateKey(Guid ContactId, string FieldKey, int Overlap);

    private sealed record RankedLookupRow(
        Guid Id,
        Guid? TenantId,
        DateTime CreatedAt,
        string DisplayName,
        bool IsActive,
        MultilingualSearchMatch Match
    );
}
