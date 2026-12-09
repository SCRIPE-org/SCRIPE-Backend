using System.Globalization;
using Academy.Application.Abstractions;
using Academy.Domain.Entities;
using Academy.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Search;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Application.Search;

/// <summary>
/// Cross-module entity lookup and natural-key batch resolver for all 9 registered Academy entities.
/// Applies tenant and operational branch scope before matching, counting, ranking, and paging,
/// enforces FLS on restricted columns, uses <see cref="MultilingualSearchNormalizer"/> /
/// <see cref="MultilingualSearchMatcher"/>, keeps PII out of <see cref="EntityLookupItem.Secondary"/>,
/// and never matches raw GUID strings.
/// </summary>
public sealed class AcademyEntityLookupProvider(
    IAcademyRepository<AcademySeason> seasons,
    IAcademyRepository<AcademyProgram> programs,
    IAcademyRepository<ProgramOffering> offerings,
    IAcademyRepository<AcademyAthlete> athletes,
    IAcademyRepository<AcademyTrial> trials,
    IAcademyRepository<AcademyEnrollment> enrollments,
    IAcademyRepository<TrainingGroup> groups,
    IAcademyRepository<TrainingSession> sessions,
    IAcademyRepository<ExternalLocation> locations,
    IOperationalScopeAccessResolver scopeAccessResolver,
    IRestrictedFieldsResolver restrictedFieldsResolver
) : IEntityLookupProvider
{
    private const string BranchOverridePermission = "branches.scope-override";

    /// <inheritdoc />
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "academy.season",
        "academy.program",
        "academy.offering",
        "academy.athlete",
        "academy.trial",
        "academy.enrollment",
        "academy.group",
        "academy.session",
        "academy.external-location",
    ];

    /// <inheritdoc />
    public bool EnforcesScopeInSearchQuery => true;

    /// <inheritdoc />
    public bool EnforcesFieldVisibilityForResolution => true;

    /// <inheritdoc />
    public async Task<PagedResult<EntityLookupRow>> SearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        var normalizedKey = request.EntityTypeKey.Trim().ToLowerInvariant();
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, PagedResult<EntityLookupRow>.MaxPageSize);

        var hasQuery = MultilingualSearchNormalizer.TryNormalize(
            request.Search,
            out var normalizedQuery
        );
        if (!string.IsNullOrWhiteSpace(request.Search) && !hasQuery)
        {
            return EmptyPage(page, pageSize);
        }

        var rows = await LoadScopedCandidatesAsync(normalizedKey, scope, ct);
        if (rows.Count == 0)
        {
            return EmptyPage(page, pageSize);
        }

        List<(EntityLookupRow Row, int Score)> matched;
        if (!hasQuery)
        {
            matched = rows.Select(c => (c.Row, 10_000)).ToList();
        }
        else
        {
            matched = [];
            foreach (var candidate in rows)
            {
                var bestScore = ScoreCandidate(normalizedQuery, candidate.SearchTerms);
                if (bestScore > 0)
                {
                    matched.Add((candidate.Row, bestScore));
                }
            }
        }

        var ordered = matched
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Row.Item.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Row.Item.Id)
            .Select(x => x.Row)
            .ToList();

        var totalCount = ordered.Count;
        var pageItems = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new PagedResult<EntityLookupRow>(pageItems, totalCount, page, pageSize);
    }

    /// <inheritdoc />
    public async Task<EntityLookupRow?> ResolveAsync(
        string entityTypeKey,
        Guid entityId,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (entityId == Guid.Empty)
            return null;

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        var candidates = await LoadScopedCandidatesAsync(
            normalizedKey,
            scope,
            ct,
            targetId: entityId
        );
        return candidates.FirstOrDefault().Row;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, EntityLookupRow>> ResolveByNaturalKeysBatchAsync(
        string entityTypeKey,
        IReadOnlyList<string> naturalKeys,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (naturalKeys.Count == 0)
            return new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);

        var normalizedKey = entityTypeKey.Trim().ToLowerInvariant();
        var cleanKeys = naturalKeys
            .Where(k => !string.IsNullOrWhiteSpace(k) && !Guid.TryParse(k.Trim(), out _))
            .Select(k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(200)
            .ToList();

        if (cleanKeys.Count == 0)
            return new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);

        var candidates = await LoadScopedCandidatesAsync(normalizedKey, scope, ct);
        var resolved = new Dictionary<string, EntityLookupRow>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawKey in cleanKeys)
        {
            var match = candidates.FirstOrDefault(c =>
                c.NaturalKeys.Any(nk =>
                    string.Equals(nk, rawKey, StringComparison.OrdinalIgnoreCase)
                )
            );
            if (match.Row is not null)
            {
                resolved[rawKey] = match.Row;
            }
        }

        return resolved;
    }

    private readonly record struct CandidateEntry(
        EntityLookupRow Row,
        IReadOnlyList<string?> SearchTerms,
        IReadOnlyList<string> NaturalKeys
    );

    private static PagedResult<EntityLookupRow> EmptyPage(int page, int pageSize) =>
        new(Array.Empty<EntityLookupRow>(), 0, page, pageSize);

    private static int ScoreCandidate(NormalizedSearchText query, IReadOnlyList<string?> terms)
    {
        var best = 0;
        foreach (var term in terms)
        {
            if (string.IsNullOrWhiteSpace(term))
                continue;
            if (!MultilingualSearchNormalizer.TryNormalize(term, out var normalizedCandidate))
                continue;
            if (MultilingualSearchMatcher.TryMatch(query, normalizedCandidate, out var match))
            {
                best = Math.Max(best, match.Score);
            }
        }

        return best;
    }

    private async Task<List<CandidateEntry>> LoadScopedCandidatesAsync(
        string entityTypeKey,
        EntityLookupScope scope,
        CancellationToken ct,
        Guid? targetId = null
    ) =>
        entityTypeKey switch
        {
            "academy.season" => await LoadSeasonsAsync(scope, targetId, ct),
            "academy.program" => await LoadProgramsAsync(scope, targetId, ct),
            "academy.offering" => await LoadOfferingsAsync(scope, targetId, ct),
            "academy.athlete" => await LoadAthletesAsync(scope, targetId, ct),
            "academy.trial" => await LoadTrialsAsync(scope, targetId, ct),
            "academy.enrollment" => await LoadEnrollmentsAsync(scope, targetId, ct),
            "academy.group" => await LoadGroupsAsync(scope, targetId, ct),
            "academy.session" => await LoadSessionsAsync(scope, targetId, ct),
            "academy.external-location" => await LoadLocationsAsync(scope, targetId, ct),
            _ => [],
        };

    private static IReadOnlyList<TEntity> QueryScopedEntities<TEntity>(
        IAcademyRepository<TEntity> repo,
        EntityLookupScope scope,
        Guid? targetId
    )
        where TEntity : AuditableEntity<Guid>, ITenantAwareEntity
    {
        var query = repo.AsNoTrackingIgnoreFilters().Where(e => !e.IsDeleted && e.TenantId != null);
        if (targetId is { } id)
            query = query.Where(e => e.Id == id);
        if (scope.TenantIds is { } tenantIds)
            query = query.Where(e => tenantIds.Contains(e.TenantId!.Value));

        return query.ToList();
    }

    private async Task<List<T>> FilterByBranchAsync<T>(
        IReadOnlyList<T> items,
        Func<T, Guid> tenantSelector,
        Func<T, Guid?> branchSelector,
        CancellationToken ct
    )
    {
        if (items.Count == 0)
            return [];

        var permitted = new List<T>(items.Count);
        foreach (var group in items.GroupBy(tenantSelector))
        {
            var tenantId = group.Key;
            if (
                await scopeAccessResolver.HasTenantWideScopeAsync(
                    tenantId,
                    BranchOverridePermission,
                    ct
                )
            )
            {
                permitted.AddRange(group);
                continue;
            }

            var branchIds = group
                .Select(branchSelector)
                .Where(b => b is { } v && v != Guid.Empty)
                .Select(b => b!.Value)
                .Distinct()
                .ToList();

            if (branchIds.Count == 0)
                continue;

            var resolved = await scopeAccessResolver.GetAccessibleBranchIdsAsync(
                tenantId,
                branchIds,
                BranchOverridePermission,
                ct
            );
            var allowed = resolved?.ToHashSet();
            if (allowed is null || allowed.Count == 0)
                continue;

            foreach (var item in group)
            {
                var branchId = branchSelector(item);
                if (
                    branchId is { } validBranch
                    && validBranch != Guid.Empty
                    && allowed.Contains(validBranch)
                )
                {
                    permitted.Add(item);
                }
            }
        }

        return permitted;
    }

    private async Task<List<CandidateEntry>> LoadSeasonsAsync(
        EntityLookupScope scope,
        Guid? targetId,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "academy-programs",
            ct
        );
        var hideNameAr = restricted.Contains("NameAr");
        var list = QueryScopedEntities(seasons, scope, targetId);

        return list.Select(s =>
            {
                var primary = string.IsNullOrWhiteSpace(s.NameEn) ? s.Id.ToString() : s.NameEn;
                var secondary = hideNameAr ? null : s.NameAr;
                return new CandidateEntry(
                    new EntityLookupRow(
                        new EntityLookupItem(
                            s.Id,
                            primary,
                            secondary,
                            s.Status != SeasonStatus.Closed
                        ),
                        s.TenantId
                    ),
                    [s.NameEn, hideNameAr ? null : s.NameAr],
                    [s.NameEn, .. (hideNameAr ? Array.Empty<string>() : [s.NameAr])]
                );
            })
            .ToList();
    }

    private async Task<List<CandidateEntry>> LoadProgramsAsync(
        EntityLookupScope scope,
        Guid? targetId,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "academy-programs",
            ct
        );
        var hideCode = restricted.Contains("Code");
        var list = QueryScopedEntities(programs, scope, targetId);

        return list.Select(p =>
            {
                var primary = string.IsNullOrWhiteSpace(p.NameEn) ? p.Code : p.NameEn;
                var secondary = hideCode ? null : p.Code;
                return new CandidateEntry(
                    new EntityLookupRow(
                        new EntityLookupItem(
                            p.Id,
                            primary,
                            secondary,
                            p.Status != ProgramStatus.Archived
                        ),
                        p.TenantId
                    ),
                    [p.NameEn, p.NameAr, hideCode ? null : p.Code],
                    [
                        .. (
                            hideCode || string.IsNullOrWhiteSpace(p.Code)
                                ? Array.Empty<string>()
                                : [p.Code]
                        ),
                        p.NameEn,
                    ]
                );
            })
            .ToList();
    }

    private async Task<List<CandidateEntry>> LoadOfferingsAsync(
        EntityLookupScope scope,
        Guid? targetId,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "academy-offerings",
            ct
        );
        var hideNameAr = restricted.Contains("NameAr");
        var raw = QueryScopedEntities(offerings, scope, targetId);
        var list = await FilterByBranchAsync(raw, o => o.TenantId!.Value, o => o.BranchId, ct);

        return list.Select(o =>
            {
                var primary = string.IsNullOrWhiteSpace(o.NameEn) ? o.Id.ToString() : o.NameEn;
                var secondary = hideNameAr ? null : o.NameAr;
                return new CandidateEntry(
                    new EntityLookupRow(
                        new EntityLookupItem(
                            o.Id,
                            primary,
                            secondary,
                            o.Status
                                is not OfferingStatus.Cancelled
                                    and not OfferingStatus.Completed
                        ),
                        o.TenantId
                    ),
                    [o.NameEn, hideNameAr ? null : o.NameAr],
                    [o.NameEn, .. (hideNameAr ? Array.Empty<string>() : [o.NameAr])]
                );
            })
            .ToList();
    }

    private async Task<List<CandidateEntry>> LoadAthletesAsync(
        EntityLookupScope scope,
        Guid? targetId,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "academy-athletes",
            ct
        );
        var hideMembership = restricted.Contains("MembershipNumber");
        var raw = QueryScopedEntities(athletes, scope, targetId);
        var list = await FilterByBranchAsync(
            raw,
            a => a.TenantId!.Value,
            a => a.PrimaryBranchId,
            ct
        );

        return list.Select(a =>
            {
                var fullEn = $"{a.FirstNameEn} {a.LastNameEn}".Trim();
                var fullAr = $"{a.FirstNameAr} {a.LastNameAr}".Trim();
                var primary = string.IsNullOrWhiteSpace(fullEn)
                    ? (string.IsNullOrWhiteSpace(fullAr) ? a.MembershipNumber : fullAr)
                    : fullEn;
                // Strictly non-PII disambiguator (MembershipNumber only — never phone, DOB, national ID, or guardian PII).
                var secondary = hideMembership ? null : a.MembershipNumber;
                return new CandidateEntry(
                    new EntityLookupRow(
                        new EntityLookupItem(
                            a.Id,
                            string.IsNullOrWhiteSpace(primary) ? a.Id.ToString() : primary,
                            secondary,
                            string.Equals(a.Status, "Active", StringComparison.OrdinalIgnoreCase)
                        ),
                        a.TenantId
                    ),
                    [fullEn, fullAr, hideMembership ? null : a.MembershipNumber],
                    hideMembership || string.IsNullOrWhiteSpace(a.MembershipNumber)
                        ? []
                        : [a.MembershipNumber]
                );
            })
            .ToList();
    }

    private async Task<List<CandidateEntry>> LoadTrialsAsync(
        EntityLookupScope scope,
        Guid? targetId,
        CancellationToken ct
    )
    {
        var raw = QueryScopedEntities(trials, scope, targetId);
        if (raw.Count == 0)
            return [];

        var offeringMap = QueryScopedEntities(offerings, scope, null).ToDictionary(o => o.Id);
        var branchFiltered = await FilterByBranchAsync(
            raw.Where(t => offeringMap.ContainsKey(t.OfferingId)).ToList(),
            t => t.TenantId!.Value,
            t => offeringMap[t.OfferingId].BranchId,
            ct
        );

        var athleteMap = QueryScopedEntities(athletes, scope, null).ToDictionary(a => a.Id);

        return branchFiltered
            .Select(t =>
            {
                athleteMap.TryGetValue(t.AthleteId, out var athlete);
                var offering = offeringMap[t.OfferingId];
                var athleteLabel = athlete is null
                    ? offering.NameEn
                    : $"{athlete.FirstNameEn} {athlete.LastNameEn}".Trim();
                var dateStr = t.ScheduledDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var primary = string.IsNullOrWhiteSpace(athleteLabel)
                    ? $"Trial {dateStr}"
                    : $"{athleteLabel} ({dateStr})";
                return new CandidateEntry(
                    new EntityLookupRow(
                        new EntityLookupItem(
                            t.Id,
                            primary,
                            $"{offering.NameEn} · {t.Status}",
                            t.Status is not TrialStatus.Cancelled and not TrialStatus.Rejected
                        ),
                        t.TenantId
                    ),
                    [athleteLabel, offering.NameEn, t.Status.ToString(), dateStr],
                    []
                );
            })
            .ToList();
    }

    private async Task<List<CandidateEntry>> LoadEnrollmentsAsync(
        EntityLookupScope scope,
        Guid? targetId,
        CancellationToken ct
    )
    {
        var raw = QueryScopedEntities(enrollments, scope, targetId);
        if (raw.Count == 0)
            return [];

        var offeringMap = QueryScopedEntities(offerings, scope, null).ToDictionary(o => o.Id);
        var branchFiltered = await FilterByBranchAsync(
            raw.Where(e => offeringMap.ContainsKey(e.OfferingId)).ToList(),
            e => e.TenantId!.Value,
            e => offeringMap[e.OfferingId].BranchId,
            ct
        );

        var athleteMap = QueryScopedEntities(athletes, scope, null).ToDictionary(a => a.Id);

        return branchFiltered
            .Select(e =>
            {
                athleteMap.TryGetValue(e.AthleteId, out var athlete);
                var offering = offeringMap[e.OfferingId];
                var athleteCode = athlete?.MembershipNumber;
                var athleteName = athlete is null
                    ? offering.NameEn
                    : $"{athlete.FirstNameEn} {athlete.LastNameEn}".Trim();
                var primary = string.IsNullOrWhiteSpace(athleteName)
                    ? offering.NameEn
                    : $"{athleteName} — {offering.NameEn}";
                var secondary = string.IsNullOrWhiteSpace(athleteCode)
                    ? e.Status.ToString()
                    : $"{athleteCode} · {e.Status}";
                return new CandidateEntry(
                    new EntityLookupRow(
                        new EntityLookupItem(
                            e.Id,
                            primary,
                            secondary,
                            e.Status
                                is EnrollmentStatus.Active
                                    or EnrollmentStatus.PendingFinance
                                    or EnrollmentStatus.Review
                        ),
                        e.TenantId
                    ),
                    [athleteName, athleteCode, offering.NameEn, e.FinanceInvoiceReference],
                    string.IsNullOrWhiteSpace(e.FinanceInvoiceReference)
                        ? []
                        : [e.FinanceInvoiceReference]
                );
            })
            .ToList();
    }

    private async Task<List<CandidateEntry>> LoadGroupsAsync(
        EntityLookupScope scope,
        Guid? targetId,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "academy-groups",
            ct
        );
        var hideCode = restricted.Contains("Code");
        var raw = QueryScopedEntities(groups, scope, targetId);
        if (raw.Count == 0)
            return [];

        var offeringMap = QueryScopedEntities(offerings, scope, null).ToDictionary(o => o.Id);
        var branchFiltered = await FilterByBranchAsync(
            raw.Where(g => offeringMap.ContainsKey(g.OfferingId)).ToList(),
            g => g.TenantId!.Value,
            g => offeringMap[g.OfferingId].BranchId,
            ct
        );

        return branchFiltered
            .Select(g =>
            {
                var primary = string.IsNullOrWhiteSpace(g.NameEn)
                    ? (g.Code ?? g.Id.ToString())
                    : g.NameEn;
                var secondary = hideCode ? null : g.Code;
                return new CandidateEntry(
                    new EntityLookupRow(
                        new EntityLookupItem(
                            g.Id,
                            primary,
                            secondary,
                            g.Status is TrainingGroupStatus.Active or TrainingGroupStatus.Draft
                        ),
                        g.TenantId
                    ),
                    [g.NameEn, g.NameAr, hideCode ? null : g.Code],
                    [
                        .. (
                            hideCode || string.IsNullOrWhiteSpace(g.Code)
                                ? Array.Empty<string>()
                                : [g.Code]
                        ),
                        g.NameEn,
                    ]
                );
            })
            .ToList();
    }

    private async Task<List<CandidateEntry>> LoadSessionsAsync(
        EntityLookupScope scope,
        Guid? targetId,
        CancellationToken ct
    )
    {
        var raw = QueryScopedEntities(sessions, scope, targetId);
        var list = await FilterByBranchAsync(raw, s => s.TenantId!.Value, s => s.BranchId, ct);

        return list.Select(s =>
            {
                var dateStr = s.OccurrenceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var primary = $"{s.GroupNameEn} ({dateStr})";
                return new CandidateEntry(
                    new EntityLookupRow(
                        new EntityLookupItem(
                            s.Id,
                            primary,
                            s.OfferingNameEn,
                            s.Status != TrainingSessionStatus.Cancelled
                        ),
                        s.TenantId
                    ),
                    [s.GroupNameEn, s.GroupNameAr, s.OfferingNameEn, s.OfferingNameAr, dateStr],
                    []
                );
            })
            .ToList();
    }

    private async Task<List<CandidateEntry>> LoadLocationsAsync(
        EntityLookupScope scope,
        Guid? targetId,
        CancellationToken ct
    )
    {
        var restricted = await restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "academy-locations",
            ct
        );
        var hideNameAr = restricted.Contains("NameAr");
        var raw = QueryScopedEntities(locations, scope, targetId);
        var list = await FilterByBranchAsync(raw, l => l.TenantId!.Value, l => l.BranchId, ct);

        return list.Select(l =>
            {
                var primary = string.IsNullOrWhiteSpace(l.NameEn) ? l.Id.ToString() : l.NameEn;
                var secondary = hideNameAr ? null : l.NameAr;
                return new CandidateEntry(
                    new EntityLookupRow(
                        new EntityLookupItem(l.Id, primary, secondary, true),
                        l.TenantId
                    ),
                    [l.NameEn, hideNameAr ? null : l.NameAr],
                    [l.NameEn, .. (hideNameAr ? Array.Empty<string>() : [l.NameAr])]
                );
            })
            .ToList();
    }
}
