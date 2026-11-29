namespace Hrms.Application.DTOs;

public record LeaveBalanceReportItemDto(
    Guid StaffMemberId,
    string EmployeeCode,
    string StaffFullName,
    string? BranchName,
    string? DepartmentName,
    decimal EntitledDays,
    decimal CarriedOverDays,
    decimal AdjustedDays,
    decimal UsedDays,
    decimal RemainingDays,
    decimal UtilizationPercentage,
    bool RequiresReview
);

public record LeaveBalancesSummaryReportResponse(
    int LeaveYear,
    int TotalEmployees,
    decimal TotalEntitledDays,
    decimal TotalCarriedOverDays,
    decimal TotalAdjustedDays,
    decimal TotalUsedDays,
    decimal TotalRemainingDays,
    decimal AverageUtilizationPercentage,
    int LowBalanceCount,
    int NegativeBalanceCount,
    int NeedsReviewCount,
    List<LeaveBalanceReportItemDto> Items
);

public record UpcomingApprovedLeaveDto(
    Guid LeaveRequestId,
    Guid StaffMemberId,
    string EmployeeCode,
    string StaffFullName,
    string? BranchName,
    string? DepartmentName,
    string LeaveTypeCode,
    string LeaveTypeName,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalDays,
    string? Reason
);

public record CarryoverResultItemDto(
    Guid StaffMemberId,
    string StaffFullName,
    decimal RemainingFromPriorYear,
    decimal CarriedOverDays,
    decimal NewTotalBalance,
    decimal OutstandingUncarriedDays = 0m,
    bool RequiresReview = false,
    string? ReviewReason = null
);

public record ExecuteCarryoverResponse(
    int FromYear,
    int ToYear,
    int ProcessedEmployeesCount,
    decimal TotalCarriedOverDays,
    List<CarryoverResultItemDto> CarriedOverBalances,
    decimal TotalOutstandingUncarriedDays = 0m,
    int EmployeesRequiringReviewCount = 0
);

public record RecordSettlementResponse(
    Guid StaffMemberId,
    int LeaveYear,
    decimal SettledDays,
    decimal PreviousRemainingDays,
    decimal NewRemainingDays,
    Guid SettlementMovementId,
    string Reason,
    decimal OutstandingDaysBefore = 0m,
    decimal OutstandingDaysAfter = 0m,
    string? EmployeeCode = null,
    string? StaffFullName = null,
    DateTime SettledAt = default
);

public record ExecuteCarryoverRequest(
    int FromYear,
    int ToYear,
    Guid? BranchId = null,
    decimal? MaxCarryoverCap = null
);

public record RecordSettlementRequest(
    Guid StaffMemberId,
    int LeaveYear,
    decimal SettledDays,
    string Reason,
    string? IdempotencyKey = null
);
