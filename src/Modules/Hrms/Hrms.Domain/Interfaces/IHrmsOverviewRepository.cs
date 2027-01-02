using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Hrms.Domain.Interfaces;

public record WorkforceOverviewCounts(
    int TotalHeadcount,
    int ActiveCount,
    int ProbationCount,
    int PendingStartCount,
    int EndedCount,
    Dictionary<Guid, int> BranchCounts,
    Dictionary<Guid, int> DepartmentCounts
);

public record ExpiringContractSummary(
    Guid StaffMemberId,
    string StaffName,
    Guid ContractId,
    string ContractNumber,
    string ContractType,
    DateOnly EndDate,
    int DaysRemaining
);

public record PendingLeaveSummary(
    Guid LeaveRequestId,
    Guid StaffMemberId,
    string StaffName,
    string LeaveTypeName,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalDays,
    string? LeaveTypeNameAr = null,
    string? LeaveTypeCode = null
);

public record AttendanceOverviewCounts(
    DateOnly AsOfDate,
    int ScheduledCount,
    int PresentCount,
    int LateCount,
    int IncompletePunchesCount,
    int ConfirmedAbsentCount,
    int ApprovedLeaveCount,
    bool HasRecordedData = false,
    bool IsNonWorkingDay = false,
    string? NonWorkingDayReason = null
);

public record CompensationOverviewCounts(
    int MonthlyHeadcount,
    int DailyHeadcount,
    int HourlyHeadcount,
    int UnassignedHeadcount,
    decimal TotalMonthlyComparableBaseRate,
    string Currency
);

public record HrmsOverviewRawData(
    WorkforceOverviewCounts Workforce,
    List<ExpiringContractSummary> ExpiringContracts,
    int ContractsExpiring30DaysCount,
    int ContractsExpiring60DaysCount,
    List<PendingLeaveSummary> PendingLeaves,
    int UnassignedCompensationCount,
    AttendanceOverviewCounts Attendance,
    CompensationOverviewCounts Compensation,
    int? PendingLeaveRequestsTotalCount = null
);

public record WorkforceCensusRow(
    Guid StaffMemberId,
    string EmployeeCode,
    string FirstName,
    string LastName,
    string? JobTitle,
    Guid? JobGradeId,
    string? JobGradeName,
    Guid? HomeBranchId,
    Guid? PrimaryDepartmentId,
    DateTime HireDate,
    string Status,
    string? FullName = null
);

public record ExpiringContractRow(
    Guid ContractId,
    string ContractNumber,
    Guid StaffMemberId,
    string StaffFirstName,
    string StaffLastName,
    Guid? HomeBranchId,
    string ContractType,
    DateTime StartDate,
    DateTime? EndDate,
    int DaysRemaining,
    string Status
);

public interface IHrmsOverviewRepository
{
    Task<HrmsOverviewRawData> GetOverviewDataAsync(
        DateOnly asOfDate,
        Guid? branchId,
        CancellationToken ct = default
    );

    Task<HrmsOverviewRawData> GetOverviewDataByBranchesAsync(
        DateOnly asOfDate,
        IReadOnlyCollection<Guid> allowedBranchIds,
        CancellationToken ct = default
    ) => GetOverviewDataAsync(asOfDate, null, ct);

    Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        Guid? departmentId,
        string? status,
        CancellationToken ct = default
    );

    Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusFilteredAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        CancellationToken ct = default
    );

    Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusByBranchesAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> allowedBranchIds,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        CancellationToken ct = default
    ) =>
        GetWorkforceCensusFilteredAsync(
            page,
            pageSize,
            search,
            null,
            departmentId,
            status,
            includeFullName,
            includeFirstName,
            includeLastName,
            includeEmployeeCode,
            ct
        );

    Task<(List<ExpiringContractRow> Items, int TotalCount)> GetExpiringContractsAsync(
        int page,
        int pageSize,
        int daysAhead,
        Guid? branchId,
        CancellationToken ct = default
    );

    Task<(List<ExpiringContractRow> Items, int TotalCount)> GetExpiringContractsByBranchesAsync(
        int page,
        int pageSize,
        int daysAhead,
        IReadOnlyCollection<Guid> allowedBranchIds,
        CancellationToken ct = default
    ) => GetExpiringContractsAsync(page, pageSize, daysAhead, null, ct);

    Task<(List<WorkforceCensusRow> Items, int TotalCount)> GetWorkforceCensusSortedAsync(
        int page,
        int pageSize,
        string? search,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        Guid? departmentId,
        string? status,
        bool includeFullName,
        bool includeFirstName,
        bool includeLastName,
        bool includeEmployeeCode,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        allowedBranchIds is not null
            ? GetWorkforceCensusByBranchesAsync(
                page,
                pageSize,
                search,
                allowedBranchIds,
                departmentId,
                status,
                includeFullName,
                includeFirstName,
                includeLastName,
                includeEmployeeCode,
                ct
            )
        : (
            !string.IsNullOrWhiteSpace(search)
            && (!includeFullName || !includeFirstName || !includeLastName || !includeEmployeeCode)
        )
            ? GetWorkforceCensusFilteredAsync(
                page,
                pageSize,
                search,
                branchId,
                departmentId,
                status,
                includeFullName,
                includeFirstName,
                includeLastName,
                includeEmployeeCode,
                ct
            )
        : GetWorkforceCensusAsync(page, pageSize, search, branchId, departmentId, status, ct);

    Task<(List<ExpiringContractRow> Items, int TotalCount)> GetExpiringContractsSortedAsync(
        int page,
        int pageSize,
        int daysAhead,
        Guid? branchId,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        allowedBranchIds is not null
            ? GetExpiringContractsByBranchesAsync(page, pageSize, daysAhead, allowedBranchIds, ct)
            : GetExpiringContractsAsync(page, pageSize, daysAhead, branchId, ct);

    Task<IReadOnlyList<Guid>?> GetDistinctStaffBranchIdsAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Guid>?>(null);
}
