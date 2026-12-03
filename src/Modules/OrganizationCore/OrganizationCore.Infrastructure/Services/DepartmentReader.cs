using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Infrastructure.Services;

/// <summary>
/// Default <see cref="IDepartmentReader"/> implementation delegating to <see cref="IDepartmentRepository"/>.
/// </summary>
public sealed class DepartmentReader : IDepartmentReader
{
    private readonly IDepartmentRepository _repository;

    public DepartmentReader(IDepartmentRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<DepartmentSummary>> GetByIdAsync(
        Guid tenantId,
        Guid departmentId,
        CancellationToken ct = default
    )
    {
        var department = await _repository.GetByIdAsync(departmentId, ct);

        if (department is null || department.IsDeleted || department.TenantId != tenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, "The referenced department was not found.");
        }

        var displayName = !string.IsNullOrWhiteSpace(department.NameEn)
            ? department.NameEn
            : department.Name;

        return new DepartmentSummary(
            department.Id,
            tenantId,
            displayName,
            department.BranchId,
            department.IsActive,
            department.Code,
            department.NameEn,
            department.NameAr
        );
    }

    public async Task<IReadOnlyDictionary<Guid, DepartmentSummary>> GetByIdsAsync(
        Guid tenantId,
        IEnumerable<Guid> departmentIds,
        CancellationToken ct = default
    )
    {
        var map = new Dictionary<Guid, DepartmentSummary>();
        if (departmentIds is null || tenantId == Guid.Empty)
        {
            return map;
        }

        var departments = await _repository.GetByIdsAsync(tenantId, departmentIds, ct);
        foreach (var department in departments)
        {
            var displayName = !string.IsNullOrWhiteSpace(department.NameEn)
                ? department.NameEn
                : department.Name;
            map[department.Id] = new DepartmentSummary(
                department.Id,
                tenantId,
                displayName,
                department.BranchId,
                department.IsActive,
                department.Code,
                department.NameEn,
                department.NameAr
            );
        }

        return map;
    }
}
