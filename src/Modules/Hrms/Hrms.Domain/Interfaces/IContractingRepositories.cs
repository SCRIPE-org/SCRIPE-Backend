using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Interfaces;

public interface IHrmsProjectRepository
{
    Task<HrmsProject?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<HrmsProject?> GetByCodeAsync(Guid tenantId, string code, CancellationToken ct = default);
    Task<IReadOnlyList<HrmsProject>> ListAsync(
        string? search = null,
        HrmsProjectStatus? status = null,
        Guid? branchId = null,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default
    );
    Task<int> CountAsync(
        string? search = null,
        HrmsProjectStatus? status = null,
        Guid? branchId = null,
        CancellationToken ct = default
    );
    Task<bool> HasBlockingChildrenAsync(Guid projectId, CancellationToken ct = default);
    Task AddAsync(HrmsProject project, CancellationToken ct = default);
    Task UpdateAsync(HrmsProject project, CancellationToken ct = default);
    Task DeleteAsync(HrmsProject project, CancellationToken ct = default);
}

public interface IConstructionSiteRepository
{
    Task<ConstructionSite?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ConstructionSite?> GetByCodeAsync(
        Guid tenantId,
        string code,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<ConstructionSite>> ListAsync(
        Guid? projectId = null,
        ConstructionSiteStatus? status = null,
        Guid? branchId = null,
        string? search = null,
        CancellationToken ct = default
    );
    Task<bool> HasBlockingReferencesAsync(Guid siteId, CancellationToken ct = default);
    Task AddAsync(ConstructionSite site, CancellationToken ct = default);
    Task UpdateAsync(ConstructionSite site, CancellationToken ct = default);
    Task DeleteAsync(ConstructionSite site, CancellationToken ct = default);
}

public interface IProjectStaffAssignmentRepository
{
    Task<ProjectStaffAssignment?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ProjectStaffAssignment>> ListAsync(
        Guid? projectId = null,
        Guid? constructionSiteId = null,
        Guid? staffMemberId = null,
        bool? activeOnly = null,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<ProjectStaffAssignment>> GetOverlappingForStaffAsync(
        Guid staffMemberId,
        DateOnly effectiveFrom,
        DateOnly? effectiveTo,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<ProjectStaffAssignment>> GetActiveInPeriodAsync(
        IReadOnlyCollection<Guid> staffIds,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    );
    Task<ProjectStaffAssignment?> GetPrimaryActiveForStaffAsync(
        Guid staffMemberId,
        DateOnly onDate,
        CancellationToken ct = default
    );
    Task AddAsync(ProjectStaffAssignment assignment, CancellationToken ct = default);
    Task UpdateAsync(ProjectStaffAssignment assignment, CancellationToken ct = default);
}

public interface IDailyWageAttendanceEntryRepository
{
    Task<DailyWageAttendanceEntry?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExistsForStaffDateProjectAsync(
        Guid staffMemberId,
        DateOnly workDate,
        Guid? projectId,
        Guid? excludeId = null,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<DailyWageAttendanceEntry>> ListAsync(
        Guid? staffMemberId = null,
        Guid? projectId = null,
        Guid? constructionSiteId = null,
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        DailyWageEntryStatus? status = null,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<DailyWageAttendanceEntry>> GetApprovedForPayrollPeriodAsync(
        IReadOnlyCollection<Guid> staffIds,
        DateOnly startDate,
        DateOnly endDate,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<DailyWageAttendanceEntry>> GetByPayrollRunIdAsync(
        Guid payrollRunId,
        CancellationToken ct = default
    );
    Task AddAsync(DailyWageAttendanceEntry entry, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<DailyWageAttendanceEntry> entries, CancellationToken ct = default);
    Task UpdateAsync(DailyWageAttendanceEntry entry, CancellationToken ct = default);
}

public interface IProjectLabourCostRepository
{
    Task<ProjectLabourCostBatch?> GetBatchByIdAsync(Guid id, CancellationToken ct = default);
    Task<ProjectLabourCostBatch?> GetBatchByPayrollRunIdAsync(
        Guid payrollRunId,
        CancellationToken ct = default
    );
    Task<IReadOnlyList<ProjectLabourCostBatch>> ListBatchesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ProjectLabourCostLine>> GetLinesByProjectAsync(
        Guid? projectId = null,
        Guid? payrollPeriodId = null,
        CancellationToken ct = default
    );
    Task AddBatchAsync(ProjectLabourCostBatch batch, CancellationToken ct = default);
    Task UpdateBatchAsync(ProjectLabourCostBatch batch, CancellationToken ct = default);
}
