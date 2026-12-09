using Core.Application.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Application.Services;

/// <summary>
/// Operational branch-scope evaluation helpers for <see cref="OrganizationTeamLookupProvider"/>.
/// </summary>
public sealed partial class OrganizationTeamLookupProvider
{
    private async Task<(IReadOnlyList<Team> Items, int TotalCount)> ExecuteScopedTeamSearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (scope.TenantIds is null)
        {
            if (
                !scope.AllowsPlatformRows
                || !OrganizationBranchScopeHelper.IsInteractiveSystemAdmin(currentUser)
            )
            {
                return (Array.Empty<Team>(), 0);
            }

            return await teams.GetLookupPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                scope.TenantIds,
                scope.AllowsPlatformRows,
                ct
            );
        }

        if (scope.TenantIds.Count == 0 && !scope.AllowsPlatformRows)
        {
            return (Array.Empty<Team>(), 0);
        }

        var tenantWideIds = new List<Guid>();
        var restrictedTenantIds = new List<Guid>();
        foreach (var tid in scope.TenantIds.Where(t => t != Guid.Empty).Distinct())
        {
            if (
                await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                    scopeResolver,
                    currentUser,
                    ct,
                    tid
                )
            )
            {
                tenantWideIds.Add(tid);
            }
            else
            {
                restrictedTenantIds.Add(tid);
            }
        }

        var allowPlatform =
            scope.AllowsPlatformRows
            && OrganizationBranchScopeHelper.IsInteractiveSystemAdmin(currentUser);

        if (restrictedTenantIds.Count == 0)
        {
            if (tenantWideIds.Count == 0 && !allowPlatform)
            {
                return (Array.Empty<Team>(), 0);
            }

            return await teams.GetLookupPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                tenantWideIds,
                allowPlatform,
                ct
            );
        }

        var branchPairs = await teams.GetLookupDistinctBranchPairsAsync(restrictedTenantIds, ct);
        var byTenant = branchPairs
            .GroupBy(p => p.TenantId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyCollection<Guid>)g.Select(x => x.BranchId).Distinct().ToList()
            );

        var allowedBranches = new HashSet<Guid>();
        foreach (var rt in restrictedTenantIds)
        {
            if (!byTenant.TryGetValue(rt, out var candidates) || candidates.Count == 0)
            {
                continue;
            }

            var granted = await scopeResolver!.GetAccessibleBranchIdsAsync(
                rt,
                candidates,
                OrganizationBranchScopeHelper.BranchOverridePermission,
                ct
            );
            foreach (var b in granted)
            {
                allowedBranches.Add(b);
            }
        }

        if (tenantWideIds.Count == 0 && allowedBranches.Count == 0 && !allowPlatform)
        {
            return (Array.Empty<Team>(), 0);
        }

        return await teams.GetLookupPagedOperationalScopedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            tenantWideIds,
            restrictedTenantIds,
            allowedBranches,
            allowPlatform,
            ct
        );
    }

    private async Task<bool> CanAccessResolvedTeamAsync(
        Team team,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (team.TenantId is null)
        {
            return scope.AllowsPlatformRows
                && OrganizationBranchScopeHelper.IsInteractiveSystemAdmin(currentUser);
        }

        var branchId = team.DepartmentNavigation?.BranchId;
        if (!branchId.HasValue && departments is not null)
        {
            var dept = await departments.GetByIdAsync(team.DepartmentId, ct);
            if (dept is not null && !dept.IsDeleted && dept.TenantId == team.TenantId)
            {
                branchId = dept.BranchId;
            }
        }

        if (!branchId.HasValue || branchId.Value == Guid.Empty)
        {
            return await OrganizationBranchScopeHelper.HasTenantWideScopeAsync(
                scopeResolver,
                currentUser,
                ct,
                team.TenantId.Value
            );
        }

        return await OrganizationBranchScopeHelper.CanAccessBranchAsync(
            scopeResolver,
            currentUser,
            branchId.Value,
            ct,
            team.TenantId.Value
        );
    }
}
