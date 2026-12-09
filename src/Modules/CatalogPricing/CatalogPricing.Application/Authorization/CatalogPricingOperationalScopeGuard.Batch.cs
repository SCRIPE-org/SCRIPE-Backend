using Core.Application.Abstractions;

namespace CatalogPricing.Application.Authorization;

public sealed partial class CatalogPricingOperationalScopeGuard
{
    public async Task<CatalogPricingAccessibleScopeFilter> ResolveAccessibleScopeAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> candidateBranchIds,
        IReadOnlyCollection<Guid> candidateDepartmentIds,
        IReadOnlyCollection<Guid> candidateSiteIds,
        IReadOnlyCollection<(Guid ProfileId, Guid ResourceId)> candidateProfiles,
        CancellationToken ct = default
    )
    {
        if (!IsTenantContextValid(tenantId))
            return EmptyFilter();

        if (await _scope.HasTenantWideScopeAsync(tenantId, ct: ct))
            return new(
                true,
                new HashSet<Guid>(),
                new HashSet<Guid>(),
                new HashSet<Guid>(),
                new HashSet<Guid>(),
                new HashSet<Guid>()
            );

        IReadOnlyDictionary<Guid, DepartmentSummary> resolvedDepts =
            new Dictionary<Guid, DepartmentSummary>();
        var distinctDepts = candidateDepartmentIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        if (distinctDepts.Length > 0 && _departments is not null)
            resolvedDepts = await _departments.GetByIdsAsync(tenantId, distinctDepts, ct);

        var allBranches = BuildCandidateBranchesUnion(candidateBranchIds, resolvedDepts);
        var allowedBranches =
            allBranches.Count > 0
                ? (
                    await _scope.GetAccessibleBranchIdsAsync(tenantId, allBranches, ct: ct)
                ).ToHashSet()
                : [];

        var allowedDepts = resolvedDepts
            .Where(kvp => allowedBranches.Contains(kvp.Value.BranchId))
            .Select(kvp => kvp.Key)
            .ToHashSet();

        var distinctSites = candidateSiteIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        var allowedSites =
            distinctSites.Length > 0
                ? (
                    await _scope.GetAccessibleSiteIdsAsync(
                        tenantId,
                        distinctSites
                            .Select(id => new OperationalScopeTarget(id, Guid.Empty, Guid.Empty))
                            .ToArray(),
                        ct
                    )
                ).ToHashSet()
                : [];

        var (allowedProfiles, allowedResources) = await ResolveAccessibleProfilesAsync(
            tenantId,
            candidateProfiles,
            ct
        );
        return new(
            false,
            allowedBranches,
            allowedDepts,
            allowedSites,
            allowedProfiles,
            allowedResources
        );
    }

    private async Task<(
        HashSet<Guid> Profiles,
        HashSet<Guid> Resources
    )> ResolveAccessibleProfilesAsync(
        Guid tenantId,
        IReadOnlyCollection<(Guid ProfileId, Guid ResourceId)> candidates,
        CancellationToken ct
    )
    {
        var allowedProfiles = new HashSet<Guid>();
        var allowedResources = new HashSet<Guid>();
        var profileIds = candidates
            .Select(c => c.ProfileId)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        if (profileIds.Length == 0 || _profiles is null)
            return (allowedProfiles, allowedResources);

        var targets = await _profiles.GetOperationalScopeTargetsAsync(tenantId, profileIds, ct);
        var byProfile = targets.ToDictionary(t => t.FacilityResourceProfileId);
        var resolvedTargets =
            new List<(Guid ProfileId, Guid ResourceId, OperationalScopeTarget Target)>();
        foreach (var (profileId, resourceId) in candidates)
        {
            if (profileId == Guid.Empty || !byProfile.TryGetValue(profileId, out var target))
                continue;

            var effectiveResourceId = resourceId != Guid.Empty ? resourceId : profileId;
            resolvedTargets.Add(
                (
                    profileId,
                    resourceId,
                    new OperationalScopeTarget(
                        target.SiteId,
                        target.FacilityId,
                        effectiveResourceId
                    )
                )
            );
        }

        if (resolvedTargets.Count == 0)
            return (allowedProfiles, allowedResources);

        var accessible = (
            await _scope.GetAccessibleResourceIdsAsync(
                tenantId,
                resolvedTargets.Select(x => x.Target).ToArray(),
                ct
            )
        ).ToHashSet();

        foreach (var item in resolvedTargets)
        {
            if (accessible.Contains(item.Target.ResourceId))
            {
                allowedProfiles.Add(item.ProfileId);
                if (item.ResourceId != Guid.Empty)
                    allowedResources.Add(item.ResourceId);
            }
        }

        return (allowedProfiles, allowedResources);
    }

    private static List<Guid> BuildCandidateBranchesUnion(
        IReadOnlyCollection<Guid> candidateBranchIds,
        IReadOnlyDictionary<Guid, DepartmentSummary> resolvedDepts
    ) =>
        candidateBranchIds
            .Concat(resolvedDepts.Values.Select(d => d.BranchId))
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
}
