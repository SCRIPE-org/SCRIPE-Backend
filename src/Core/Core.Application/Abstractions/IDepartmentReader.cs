using Core.Application.Common;

namespace Core.Application.Abstractions;

/// <summary>
/// Summary representation of a department for cross-module reference validation.
/// </summary>
public record DepartmentSummary(
    Guid Id,
    Guid TenantId,
    string Name,
    Guid BranchId,
    bool IsActive,
    string? Code = null,
    string? NameEn = null,
    string? NameAr = null
);

/// <summary>
/// Cross-module read contract for Department entities owned by OrganizationCore.
/// </summary>
public interface IDepartmentReader
{
    Task<Result<DepartmentSummary>> GetByIdAsync(
        Guid tenantId,
        Guid departmentId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolves multiple departments for a single tenant in one batched query.
    /// </summary>
    async Task<IReadOnlyDictionary<Guid, DepartmentSummary>> GetByIdsAsync(
        Guid tenantId,
        IEnumerable<Guid> departmentIds,
        CancellationToken ct = default
    )
    {
        var results = new Dictionary<Guid, DepartmentSummary>();
        if (departmentIds is null || tenantId == Guid.Empty)
        {
            return results;
        }

        foreach (var departmentId in departmentIds.Distinct())
        {
            var res = await GetByIdAsync(tenantId, departmentId, ct);
            if (res.IsSuccess && res.Value is not null)
            {
                results[departmentId] = res.Value;
            }
        }

        return results;
    }
}
