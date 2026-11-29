using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

public record CreatePayrollPeriodRequest(
    int Year,
    int Month,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    string? Name = null
);

public record PayrollPeriodResponse(
    string Id,
    int Year,
    int Month,
    DateOnly StartDate,
    DateOnly EndDate,
    string Name,
    PayrollPeriodStatus Status,
    int RunsCount,
    string? LatestRunId,
    PayrollRunStatus? LatestRunStatus
);

public record GenerateDraftPayrollRunRequest(
    string PayrollPeriodId,
    string? Notes = null
);

public record RecalculateDraftPayrollRunRequest(
    string? Notes = null
);

public record FinalizePayrollRunRequest(
    string? Notes = null,
    bool ForceOverrideReviewAlerts = false
);

public record RecordPayrollPaymentReferenceRequest(
    string ReferenceNumber,
    string PaymentMethod,
    string? Notes = null
);

public record PayrollRunListResponse(
    string Id,
    string PayrollPeriodId,
    string PeriodName,
    int Year,
    int Month,
    string RunNumber,
    DateTimeOffset RunDate,
    PayrollRunStatus Status,
    decimal? TotalGrossEarnings,
    decimal? TotalNetPayable,
    int TotalEmployeesCount,
    int NeedsReviewCount,
    string? Notes,
    bool IsRedacted,
    DateTimeOffset? FinalizedAtUtc = null,
    string? FinalizedBy = null,
    PayrollPaymentStatus PaymentStatus = PayrollPaymentStatus.NotReported,
    string? PaymentReference = null,
    string? PaymentMethod = null,
    DateTimeOffset? PaymentReportedAtUtc = null
);

public record PayrollRunDetailResponse(
    string Id,
    string PayrollPeriodId,
    string PeriodName,
    int Year,
    int Month,
    DateOnly StartDate,
    DateOnly EndDate,
    string RunNumber,
    DateTimeOffset RunDate,
    PayrollRunStatus Status,
    decimal? TotalGrossEarnings,
    decimal? TotalNetPayable,
    int TotalEmployeesCount,
    int NeedsReviewCount,
    string? Notes,
    bool IsRedacted,
    IReadOnlyList<PayrollEmployeeSummaryDto> Employees,
    DateTimeOffset? FinalizedAtUtc = null,
    string? FinalizedBy = null,
    PayrollPaymentStatus PaymentStatus = PayrollPaymentStatus.NotReported,
    string? PaymentReference = null,
    string? PaymentMethod = null,
    DateTimeOffset? PaymentReportedAtUtc = null
);

public record PayrollEmployeeSummaryDto(
    string Id,
    string StaffMemberId,
    string EmployeeCode,
    string EmployeeName,
    string? DepartmentName,
    WageBasis WageBasis,
    decimal? BaseRate,
    decimal? BaseEarnings,
    decimal? RecurringAllowances,
    decimal? OneOffEarnings,
    decimal? ApprovedOvertimeEarnings,
    decimal? RecordedDeductions,
    decimal? GrossEarnings,
    decimal? EmployeeStatutoryWithholdings,
    decimal? EmployerStatutoryContributions,
    decimal? NetPayable,
    bool RequiresReview,
    string? ReviewReason,
    bool IsRedacted
);

public record PayrollEmployeeDetailResponse(
    string Id,
    string PayrollRunId,
    string RunNumber,
    string PeriodName,
    DateOnly StartDate,
    DateOnly EndDate,
    string StaffMemberId,
    string EmployeeCode,
    string EmployeeName,
    string? JobTitle,
    string? DepartmentName,
    WageBasis WageBasis,
    decimal? BaseRate,
    decimal? BaseEarnings,
    decimal? RecurringAllowances,
    decimal? OneOffEarnings,
    decimal? ApprovedOvertimeEarnings,
    decimal? RecordedDeductions,
    decimal? GrossEarnings,
    decimal? EmployeeStatutoryWithholdings,
    decimal? EmployerStatutoryContributions,
    decimal? NetPayable,
    bool RequiresReview,
    string? ReviewReason,
    bool IsRedacted,
    IReadOnlyList<PayrollLineItemDto> LineItems
);

public record PayrollLineItemDto(
    string Id,
    PayrollLineType LineType,
    string Description,
    decimal? Amount,
    string? CalculationDetails,
    bool IsPendingReview,
    bool IsRedacted
);

public record EmployeePayslipResponse(
    string EmployeeResultId,
    string PayrollRunId,
    string RunNumber,
    string PeriodName,
    DateOnly StartDate,
    DateOnly EndDate,
    string StaffMemberId,
    string EmployeeCode,
    string EmployeeName,
    string? JobTitle,
    string? DepartmentName,
    WageBasis WageBasis,
    decimal? BaseRate,
    decimal? BaseEarnings,
    decimal? RecurringAllowances,
    decimal? OneOffEarnings,
    decimal? ApprovedOvertimeEarnings,
    decimal? GrossEarnings,
    decimal? EmployeeSocialInsurance,
    decimal? IncomeTaxWithholding,
    decimal? MartyrsFund,
    decimal? AuthorizedDeductions,
    decimal? TotalEmployeeWithholdings,
    decimal? NetPayable,
    decimal? EmployerSocialInsurance,
    PayrollRunStatus RunStatus,
    DateTimeOffset? FinalizedAtUtc,
    PayrollPaymentStatus PaymentStatus,
    string? PaymentReference,
    string? PaymentMethod,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyList<PayrollLineItemDto> LineItems
);
