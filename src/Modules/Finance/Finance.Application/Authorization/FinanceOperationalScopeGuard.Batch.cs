using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Domain.Interfaces;

namespace Finance.Application.Authorization;

public sealed partial class FinanceOperationalScopeGuard
{
    public async Task<Result<FinanceScopeQueryFilter>> ResolveAccessibleScopeAsync(
        Guid tenantId,
        FinanceScopeCandidates candidates,
        Guid? filterBranchId = null,
        Guid? filterSiteId = null,
        Guid? filterDepartmentId = null,
        Guid? filterProfileId = null,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(candidates);

        if (!IsTenantContextValid(tenantId))
            return NotFoundError();

        if (
            filterBranchId.HasValue
            || filterSiteId.HasValue
            || filterDepartmentId.HasValue
            || filterProfileId.HasValue
        )
        {
            var filterAccess = await EnsureFilterCoordinatesAccessibleAsync(
                tenantId,
                filterBranchId,
                filterSiteId,
                filterDepartmentId,
                filterProfileId,
                ct
            );
            if (!filterAccess.IsSuccess)
                return filterAccess.Error;
        }

        if (await _scope.HasTenantWideScopeAsync(tenantId, ct: ct))
        {
            return new FinanceScopeQueryFilter(
                IsTenantWide: true,
                AllowedBranchIds: Array.Empty<Guid>(),
                AllowedDepartmentIds: Array.Empty<Guid>(),
                AllowedSiteIds: Array.Empty<Guid>(),
                AllowedProfileIds: Array.Empty<Guid>(),
                AllowedResourceIds: Array.Empty<Guid>(),
                FilterBranchId: filterBranchId,
                FilterSiteId: filterSiteId,
                FilterDepartmentId: filterDepartmentId,
                FilterProfileId: filterProfileId
            );
        }

        IReadOnlyDictionary<Guid, DepartmentSummary> resolvedDepts =
            new Dictionary<Guid, DepartmentSummary>();
        var distinctDepts = candidates
            .DepartmentIds.Concat(filterDepartmentId.HasValue ? [filterDepartmentId.Value] : [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        if (distinctDepts.Length > 0 && _departments is not null)
            resolvedDepts = await _departments.GetByIdsAsync(tenantId, distinctDepts, ct);

        var allBranches = candidates
            .BranchIds.Concat(filterBranchId.HasValue ? [filterBranchId.Value] : [])
            .Concat(resolvedDepts.Values.Select(d => d.BranchId))
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        var allowedBranches =
            allBranches.Length > 0
                ? (
                    await _scope.GetAccessibleBranchIdsAsync(tenantId, allBranches, ct: ct)
                ).ToHashSet()
                : [];

        var allowedDepts = resolvedDepts
            .Where(kvp => allowedBranches.Contains(kvp.Value.BranchId))
            .Select(kvp => kvp.Key)
            .ToHashSet();

        var distinctSites = candidates
            .SiteIds.Concat(filterSiteId.HasValue ? [filterSiteId.Value] : [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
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

        var profileCandidates = candidates.ProfileTargets.ToList();
        if (filterProfileId is { } fp && fp != Guid.Empty)
            profileCandidates.Add((fp, Guid.Empty));

        var (allowedProfiles, allowedResources) = await ResolveAccessibleProfilesAsync(
            tenantId,
            profileCandidates,
            ct
        );

        return new FinanceScopeQueryFilter(
            IsTenantWide: false,
            AllowedBranchIds: allowedBranches,
            AllowedDepartmentIds: allowedDepts,
            AllowedSiteIds: allowedSites,
            AllowedProfileIds: allowedProfiles,
            AllowedResourceIds: allowedResources,
            FilterBranchId: filterBranchId,
            FilterSiteId: filterSiteId,
            FilterDepartmentId: filterDepartmentId,
            FilterProfileId: filterProfileId
        );
    }

    private async Task<Result> EnsureFilterCoordinatesAccessibleAsync(
        Guid tenantId,
        Guid? filterBranchId,
        Guid? filterSiteId,
        Guid? filterDepartmentId,
        Guid? filterProfileId,
        CancellationToken ct
    )
    {
        if (await _scope.HasTenantWideScopeAsync(tenantId, ct: ct))
        {
            if (
                filterDepartmentId is { } depId
                && depId != Guid.Empty
                && filterBranchId is { } brId
            )
            {
                if (_departments is null)
                    return NotFound();
                var dep = await _departments.GetByIdAsync(tenantId, depId, ct);
                if (!dep.IsSuccess || dep.Value.BranchId != brId)
                    return NotFound();
            }

            return Result.Success();
        }

        return await EnsureCanAccessScopeAsync(
            tenantId,
            filterBranchId,
            filterSiteId,
            filterDepartmentId,
            filterProfileId,
            schedulableResourceId: null,
            ct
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
}
