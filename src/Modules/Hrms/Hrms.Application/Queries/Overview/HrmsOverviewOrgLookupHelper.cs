using Core.Application.Abstractions;

namespace Hrms.Application.Queries.Overview;

/// <summary>
/// Shared batched cross-module branch and department lookup helper for HRMS overview queries.
/// </summary>
internal static class HrmsOverviewOrgLookupHelper
{
    public static async Task<Dictionary<Guid, string>> ResolveBranchNamesAsync(
        IBranchReader? branchReader,
        Guid? tenantId,
        IEnumerable<Guid> branchIds,
        CancellationToken ct
    )
    {
        var names = new Dictionary<Guid, string>();
        if (branchReader is null || !tenantId.HasValue || tenantId.Value == Guid.Empty)
            return names;

        var distinctIds = branchIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return names;

        var batched = await branchReader.GetByIdsAsync(tenantId.Value, distinctIds, ct);
        if (batched is IDictionary<Guid, BranchSummary>)
        {
            foreach (var (id, summary) in batched)
            {
                if (!string.IsNullOrWhiteSpace(summary.Name))
                    names[id] = summary.Name;
            }
            return names;
        }

        foreach (var branchId in distinctIds)
        {
            var res = await branchReader.GetByIdAsync(tenantId.Value, branchId, ct);
            if (res.IsSuccess && !string.IsNullOrWhiteSpace(res.Value?.Name))
                names[branchId] = res.Value.Name;
        }

        return names;
    }

    public static async Task<Dictionary<Guid, DepartmentSummary>> ResolveDepartmentSummariesAsync(
        IDepartmentReader? departmentReader,
        Guid? tenantId,
        IEnumerable<Guid> departmentIds,
        CancellationToken ct
    )
    {
        var map = new Dictionary<Guid, DepartmentSummary>();
        if (departmentReader is null || !tenantId.HasValue || tenantId.Value == Guid.Empty)
            return map;

        var distinctIds = departmentIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return map;

        var batched = await departmentReader.GetByIdsAsync(tenantId.Value, distinctIds, ct);
        if (batched is IDictionary<Guid, DepartmentSummary>)
        {
            foreach (var (id, summary) in batched)
                map[id] = summary;
            return map;
        }

        foreach (var deptId in distinctIds)
        {
            var res = await departmentReader.GetByIdAsync(tenantId.Value, deptId, ct);
            if (res.IsSuccess && res.Value is not null)
                map[deptId] = res.Value;
        }

        return map;
    }
}
