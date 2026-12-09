using Core.Application.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Application.Services;

/// <summary>
/// Operational branch-scoped staff lookup search and access-enforcement helpers.
/// </summary>
public sealed partial class HrmsStaffLookupProvider
{
    private async Task<(
        IReadOnlyList<StaffMember> Items,
        int TotalCount
    )> ExecuteScopedLookupSearchAsync(
        EntityLookupRequest request,
        EntityLookupScope scope,
        IReadOnlyList<string>? emailSearchAliases,
        CancellationToken ct
    )
    {
        if (scope.TenantIds is null)
        {
            if (!scope.AllowsPlatformRows || !HrmsBranchScopeHelper.IsTenantWideBypass(currentUser))
            {
                return (Array.Empty<StaffMember>(), 0);
            }

            return await staffMembers.GetLookupPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                sortBy: "FirstName",
                sortDirection: "asc",
                tenantIds: scope.TenantIds,
                includePlatformRows: scope.AllowsPlatformRows,
                emailSearchAliases,
                ct
            );
        }

        if (scope.TenantIds.Count == 0 && !scope.AllowsPlatformRows)
        {
            return (Array.Empty<StaffMember>(), 0);
        }

        var tenantWideIds = new List<Guid>();
        var restrictedTenantIds = new List<Guid>();
        foreach (var tid in scope.TenantIds.Where(t => t != Guid.Empty).Distinct())
        {
            if (
                await HrmsBranchScopeHelper.HasTenantWideScopeAsync(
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
            scope.AllowsPlatformRows && HrmsBranchScopeHelper.IsTenantWideBypass(currentUser);
        if (restrictedTenantIds.Count == 0)
        {
            if (tenantWideIds.Count == 0 && !allowPlatform)
            {
                return (Array.Empty<StaffMember>(), 0);
            }

            return await staffMembers.GetLookupPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                sortBy: "FirstName",
                sortDirection: "asc",
                tenantIds: tenantWideIds,
                includePlatformRows: allowPlatform,
                emailSearchAliases,
                ct
            );
        }

        var branchPairs = await staffMembers.GetLookupDistinctBranchPairsAsync(
            restrictedTenantIds,
            ct
        );
        var branchesByTenant = branchPairs
            .GroupBy(p => p.TenantId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyCollection<Guid>)g.Select(x => x.BranchId).Distinct().ToList()
            );

        var allowedBranches = new HashSet<Guid>();
        foreach (var rt in restrictedTenantIds)
        {
            if (!branchesByTenant.TryGetValue(rt, out var candidates) || candidates.Count == 0)
            {
                continue;
            }

            var granted = await scopeResolver!.GetAccessibleBranchIdsAsync(
                rt,
                candidates,
                HrmsBranchScopeHelper.BranchOverridePermission,
                ct
            );
            foreach (var b in granted)
            {
                allowedBranches.Add(b);
            }
        }

        if (tenantWideIds.Count == 0 && allowedBranches.Count == 0 && !allowPlatform)
        {
            return (Array.Empty<StaffMember>(), 0);
        }

        return await staffMembers.GetLookupPagedOperationalScopedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            sortBy: "FirstName",
            sortDirection: "asc",
            tenantWideIds,
            restrictedTenantIds,
            allowedBranches,
            allowPlatform,
            emailSearchAliases,
            ct
        );
    }
}
