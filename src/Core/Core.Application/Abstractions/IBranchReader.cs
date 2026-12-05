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
}
