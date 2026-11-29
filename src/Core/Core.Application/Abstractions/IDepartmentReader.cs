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
    string? NameAr = null);

/// <summary>
/// Cross-module read contract for Department entities owned by OrganizationCore.
/// </summary>
public interface IDepartmentReader
{
    Task<Result<DepartmentSummary>> GetByIdAsync(Guid tenantId, Guid departmentId, CancellationToken ct = default);
}
