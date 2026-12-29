using System;
using System.Collections.Generic;
using Core.Application.Common;

namespace Hrms.Application.DTOs;

public record HrmsOverviewResponse(
    WorkforcePulseDto Workforce,
    AttentionPulseDto Attention,
    AttendanceSnapshotDto Attendance,
    CompensationOverviewDto Compensation
);

public record WorkforcePulseDto(
    int TotalHeadcount,
    int ActiveCount,
    int ProbationCount,
    int PendingStartCount,
    int EndedCount,
    List<DistributionItemDto> BranchDistribution,
    List<DistributionItemDto> DepartmentDistribution
);

public record DistributionItemDto(string Id, string Name, int Count, string? NameAr = null);

public record AttentionPulseDto(
    int ContractsExpiring30DaysCount,
    int ContractsExpiring60DaysCount,
    List<ExpiringContractSummaryDto> ExpiringContracts,
    int PendingLeaveRequestsCount,
    List<PendingLeaveSummaryDto> PendingLeaveRequests,
    int UnassignedCompensationCount
);

public record ExpiringContractSummaryDto(
    string StaffMemberId,
    string StaffName,
    string ContractId,
    string ContractNumber,
    string ContractType,
    DateOnly EndDate,
    int DaysRemaining
);

public record PendingLeaveSummaryDto(
    string LeaveRequestId,
    string StaffMemberId,
    string StaffName,
    string LeaveTypeName,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalDays,
    string? LeaveTypeNameAr = null,
    string? LeaveTypeCode = null
);

public record AttendanceSnapshotDto(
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

public record CompensationOverviewDto(
    bool IsRestricted,
    int? MonthlyHeadcount,
    int? DailyHeadcount,
    int? HourlyHeadcount,
    int? UnassignedHeadcount,
    decimal? TotalMonthlyComparableBaseRate,
    string Currency
);

public record WorkforceCensusReportItemDto(
    string StaffMemberId,
    string EmployeeCode,
    string FullName,
    string? JobTitle,
    string? JobGradeName,
    string? BranchId,
    string? PrimaryDepartmentId,
    DateOnly HireDate,
    string Status,
    string? HomeBranchName = null,
    string? PrimaryDepartmentName = null
);

public record ExpiringContractReportItemDto(
    string ContractId,
    string ContractNumber,
    string StaffMemberId,
    string StaffName,
    string? BranchId,
    string ContractType,
    DateOnly StartDate,
    DateOnly? EndDate,
    int DaysRemaining,
    string Status
);
