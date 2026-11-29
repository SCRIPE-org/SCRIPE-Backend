using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

public sealed record LeaveBalanceResponse(
    string Id,
    string StaffMemberId,
    string EmployeeCode,
    string StaffFullName,
    int LeaveYear,
    decimal EntitledDays,
    decimal OpeningBalanceDays,
    decimal CarriedOverDays,
    decimal AdjustedDays,
    decimal UsedDays,
    decimal RemainingDays,
    int PriorServiceYears,
    bool HasVerifiedDisability,
    bool IsHazardousLocation,
    decimal? CompanyPolicyDaysOverride,
    string? EntitlementRuleApplied,
    bool RequiresReview,
    string? ReviewReason,
    string? Notes,
    DateTime UpdatedAt
);

public sealed record LeaveBalanceListResponse(
    string Id,
    string StaffMemberId,
    string EmployeeCode,
    string StaffFullName,
    string? DepartmentName,
    string? BranchName,
    int LeaveYear,
    decimal EntitledDays,
    decimal OpeningBalanceDays,
    decimal CarriedOverDays,
    decimal AdjustedDays,
    decimal UsedDays,
    decimal RemainingDays,
    bool RequiresReview
);

public sealed record LeaveBalanceMovementResponse(
    string Id,
    string LeaveBalanceId,
    string StaffMemberId,
    LeaveBalanceMovementType MovementType,
    decimal AmountDays,
    decimal BalanceAfter,
    string Reason,
    string? ReferenceId,
    string? IdempotencyKey,
    DateTime CreatedAt
);

public sealed record AdjustLeaveBalanceRequest(
    decimal AmountDays,
    string Reason,
    string? IdempotencyKey = null
);

public sealed record SetOpeningBalanceRequest(
    decimal OpeningBalanceDays,
    string Reason
);

public sealed record CalculateEntitlementRequest(
    int? PriorServiceYears = null,
    bool? HasVerifiedDisability = null,
    bool? IsHazardousLocation = null,
    decimal? CompanyPolicyDaysOverride = null
);

public sealed record AnnualLeaveCalculationPreviewResponse(
    string StaffMemberId,
    string StaffFullName,
    DateOnly HireDate,
    DateOnly? DateOfBirth,
    int LeaveYear,
    int PriorServiceYears,
    bool HasVerifiedDisability,
    bool IsHazardousLocation,
    decimal? CompanyPolicyDaysOverride,
    decimal StatutoryDays,
    decimal CalculatedEntitledDays,
    string RuleApplied,
    bool RequiresReview,
    string? ReviewReason
);
