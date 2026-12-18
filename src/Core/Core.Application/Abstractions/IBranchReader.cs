using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Summary representation of a branch for cross-module reference validation.
/// </summary>
public record BranchSummary(
    Guid Id,
    Guid TenantId,
    string Name,
    string? Code,
    bool IsActive,
    string? TimeZone = null
);

/// <summary>
/// Cross-module read contract for Branch entities owned by OrganizationCore.
/// </summary>
public interface IBranchReader
{
    Task<Result<BranchSummary>> GetByIdAsync(
        Guid tenantId,
        Guid branchId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolves multiple branches for a single tenant in one batched query.
    /// </summary>
    async Task<IReadOnlyDictionary<Guid, BranchSummary>> GetByIdsAsync(
        Guid tenantId,
        IEnumerable<Guid> branchIds,
        CancellationToken ct = default
    )
    {
        var results = new Dictionary<Guid, BranchSummary>();
        if (branchIds is null || tenantId == Guid.Empty)
        {
            return results;
        }

        foreach (var branchId in branchIds.Where(id => id != Guid.Empty).Distinct())
        {
            var res = await GetByIdAsync(tenantId, branchId, ct);
            if (res.IsSuccess && res.Value is not null)
            {
                results[branchId] = res.Value;
            }
        }

        return results;
    }
}
