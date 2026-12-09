using Core.Application.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Application.Services;

/// <summary>
/// Operational branch-scope evaluation helpers for <see cref="OrganizationBranchLookupProvider"/>.
/// </summary>
public sealed partial class OrganizationBranchLookupProvider
{
    private async Task<(
        IReadOnlyList<Branch> Items,
        int TotalCount,
        bool MayHaveMoreResults
    )> ExecuteScopedFuzzySearchAsync(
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
                return (Array.Empty<Branch>(), 0, false);
            }

            return await branches.GetFuzzyLookupPagedAsync(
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
            return (Array.Empty<Branch>(), 0, false);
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
                return (Array.Empty<Branch>(), 0, false);
            }

            return await branches.GetFuzzyLookupPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                tenantWideIds,
                allowPlatform,
                ct
            );
        }

        var pairs = await branches.GetLookupDistinctPairsAsync(restrictedTenantIds, ct);
        var byTenant = pairs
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
            return (Array.Empty<Branch>(), 0, false);
        }

        return await branches.GetFuzzyLookupPagedOperationalScopedAsync(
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

    private async Task<bool> CanAccessResolvedBranchAsync(
        Branch branch,
        EntityLookupScope scope,
        CancellationToken ct
    )
    {
        if (branch.TenantId is null)
        {
            return scope.AllowsPlatformRows
                && OrganizationBranchScopeHelper.IsInteractiveSystemAdmin(currentUser);
        }

        return await OrganizationBranchScopeHelper.CanAccessBranchAsync(
            scopeResolver,
            currentUser,
            branch.Id,
            ct,
            branch.TenantId.Value
        );
    }
}
