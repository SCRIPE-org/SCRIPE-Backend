using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

// ── Projects ─────────────────────────────────────────────────────────
public sealed record CreateHrmsProjectRequest(
    string Code,
    string Name,
    string? NameAr = null,
    string? Description = null,
    string? ClientName = null,
    string? ContractReference = null,
    string? BranchId = null,
    string? DepartmentId = null,
    string? ProjectManagerStaffId = null,
    DateOnly? StartDate = null,
    DateOnly? PlannedEndDate = null,
    decimal? BudgetAmount = null,
    string Currency = "EGP"
);

public sealed record UpdateHrmsProjectRequest(
    string Name,
    string? NameAr = null,
    string? Description = null,
    string? ClientName = null,
    string? ContractReference = null,
    string? BranchId = null,
    string? DepartmentId = null,
    string? ProjectManagerStaffId = null,
    DateOnly? StartDate = null,
    DateOnly? PlannedEndDate = null,
    DateOnly? ActualEndDate = null,
    decimal? BudgetAmount = null,
    string Currency = "EGP"
);

public sealed record ChangeHrmsProjectStatusRequest(
    HrmsProjectStatus Status,
    DateOnly? ActualEndDate = null
);

public sealed record HrmsProjectDto(
    string Id,
    string Code,
    string Name,
    string? NameAr,
    string? Description,
    string? ClientName,
    string? ContractReference,
    HrmsProjectStatus Status,
    string? BranchId,
    string? DepartmentId,
    string? ProjectManagerStaffId,
    string? ProjectManagerName,
    DateOnly? StartDate,
    DateOnly? PlannedEndDate,
    DateOnly? ActualEndDate,
    decimal? BudgetAmount,
    string Currency,
    int SiteCount,
    int ActiveAssignmentsCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

public sealed record HrmsProjectListResponse(
    IReadOnlyList<HrmsProjectDto> Items,
    int TotalCount,
    int Page,
    int PageSize
);

// ── Construction Sites ───────────────────────────────────────────────
public sealed record CreateConstructionSiteRequest(
    string ProjectId,
    string Code,
    string Name,
    string? NameAr = null,
    string? Address = null,
    string? City = null,
    string? OrganizationSiteId = null,
    string? BranchId = null,
    string? SiteSupervisorStaffId = null,
    decimal? Latitude = null,
    decimal? Longitude = null,
    int GeofenceRadiusMeters = 200,
    bool RequireGeofenceCheck = true,
    string TimeZone = "Africa/Cairo"
);

public sealed record UpdateConstructionSiteRequest(
    string Name,
    string? NameAr = null,
    string? Address = null,
    string? City = null,
    string? OrganizationSiteId = null,
    string? BranchId = null,
    string? SiteSupervisorStaffId = null,
    decimal? Latitude = null,
    decimal? Longitude = null,
    int GeofenceRadiusMeters = 200,
    bool RequireGeofenceCheck = true,
    string TimeZone = "Africa/Cairo"
);

public sealed record ChangeConstructionSiteStatusRequest(ConstructionSiteStatus Status);

public sealed record ConstructionSiteDto(
    string Id,
    string ProjectId,
    string ProjectCode,
    string ProjectName,
    string Code,
    string Name,
    string? NameAr,
    string? Address,
    string? City,
    string? OrganizationSiteId,
    string? BranchId,
    string? SiteSupervisorStaffId,
    string? SiteSupervisorName,
    ConstructionSiteStatus Status,
    decimal? Latitude,
    decimal? Longitude,
    int GeofenceRadiusMeters,
    bool RequireGeofenceCheck,
    string TimeZone,
    DateTime CreatedAt
);

// ── Project Staff Assignments ────────────────────────────────────────
public sealed record CreateProjectStaffAssignmentRequest(
    string ProjectId,
    string? ConstructionSiteId,
    string StaffMemberId,
    string? RoleOnProject = null,
    decimal AllocationPercentage = 100m,
    DateOnly EffectiveFrom = default,
    DateOnly? EffectiveTo = null,
    bool IsPrimary = false,
    string? Notes = null
);

public sealed record UpdateProjectStaffAssignmentRequest(
    string? ConstructionSiteId = null,
    string? RoleOnProject = null,
    decimal AllocationPercentage = 100m,
    DateOnly EffectiveFrom = default,
    DateOnly? EffectiveTo = null,
    bool IsPrimary = false,
    bool IsActive = true,
    string? Notes = null
);

public sealed record EndProjectStaffAssignmentRequest(DateOnly EffectiveTo, string? Notes = null);

public sealed record ProjectStaffAssignmentDto(
    string Id,
    string ProjectId,
    string ProjectCode,
    string ProjectName,
    string? ConstructionSiteId,
    string? ConstructionSiteName,
    string StaffMemberId,
    string EmployeeCode,
    string StaffMemberName,
    string? RoleOnProject,
    decimal AllocationPercentage,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsPrimary,
    bool IsActive,
    string? Notes
);

// ── GPS Attendance ───────────────────────────────────────────────────
public sealed record GpsPunchRequest(
    string StaffMemberId,
    string? ConstructionSiteId = null,
    decimal? Latitude = null,
    decimal? Longitude = null,
    decimal? AccuracyMeters = null,
    bool FlagOutsideGeofenceForReview = false,
    string? GeofenceOverrideReason = null,
    string? DeviceInfo = null,
    string? Notes = null
);

public sealed record GpsAttendanceResponse(
    string AttendanceRecordId,
    string StaffMemberId,
    DateOnly Date,
    DateTimeOffset? CheckInTime,
    DateTimeOffset? CheckOutTime,
    decimal TotalWorkedHours,
    AttendanceStatus Status,
    AttendanceSource Source,
    string? ProjectId,
    string? ProjectName,
    string? ConstructionSiteId,
    string? ConstructionSiteName,
    GeofenceValidationStatus GeofenceStatus,
    decimal? DistanceFromSiteMeters,
    int? AllowedGeofenceRadiusMeters,
    string Timezone,
    string Message
);

// ── Daily-Wage Labour ────────────────────────────────────────────────
public sealed record CreateDailyWageEntryRequest(
    string StaffMemberId,
    string? ProjectId,
    string? ConstructionSiteId,
    DateOnly WorkDate,
    decimal PayableUnits = 1m,
    decimal OvertimeUnits = 0m,
    decimal? DailyRateOverride = null,
    decimal? OvertimeRateOverride = null,
    string? AttendanceRecordId = null,
    string? Notes = null
);

public sealed record BulkCreateDailyWageEntriesRequest(
    IReadOnlyList<CreateDailyWageEntryRequest> Entries
);

public sealed record UpdateDailyWageEntryRequest(
    string? ProjectId,
    string? ConstructionSiteId,
    decimal PayableUnits,
    decimal OvertimeUnits,
    decimal? DailyRateOverride = null,
    decimal? OvertimeRateOverride = null,
    string? Notes = null
);

public sealed record RejectDailyWageEntryRequest(string Reason);

public sealed record DailyWageEntryDto(
    string Id,
    string StaffMemberId,
    string EmployeeCode,
    string StaffMemberName,
    string? TradeSpecialty,
    string? ProjectId,
    string? ProjectName,
    string? ConstructionSiteId,
    string? ConstructionSiteName,
    DateOnly WorkDate,
    decimal PayableUnits,
    decimal? DailyRate,
    decimal OvertimeUnits,
    decimal? OvertimeRate,
    decimal? TotalAmount,
    string Currency,
    DailyWageEntryStatus Status,
    string? PayrollRunId,
    string? ApprovedBy,
    DateTimeOffset? ApprovedAtUtc,
    string? RejectionReason,
    string? Notes,
    bool IsRedacted
);

public sealed record DailyWageSummaryDto(
    int TotalEntries,
    int ApprovedEntries,
    int PendingEntries,
    int PaidEntries,
    decimal TotalPayableUnits,
    decimal TotalOvertimeUnits,
    decimal? TotalAmount,
    string Currency,
    bool IsRedacted
);

// ── Project Labour Cost Allocation ───────────────────────────────────
public sealed record GenerateProjectLabourCostRequest(string PayrollRunId, string? Notes = null);

public sealed record FinalizeProjectLabourCostRequest(string? Notes = null);

public sealed record ProjectLabourCostBatchDto(
    string Id,
    string PayrollRunId,
    string RunNumber,
    string PayrollPeriodId,
    string PeriodName,
    int Year,
    int Month,
    LabourCostAllocationStatus Status,
    decimal? TotalPayrollCost,
    decimal? TotalAllocatedCost,
    decimal? TotalUnallocatedCost,
    decimal ReconciliationVariance,
    string Currency,
    DateTimeOffset GeneratedAtUtc,
    string? GeneratedBy,
    DateTimeOffset? FinalizedAtUtc,
    string? FinalizedBy,
    string? Notes,
    bool IsRedacted
);

public sealed record ProjectLabourCostLineDto(
    string Id,
    string StaffMemberId,
    string EmployeeCode,
    string StaffMemberName,
    string? ProjectId,
    string? ProjectCode,
    string? ProjectName,
    string? ConstructionSiteId,
    string? ConstructionSiteName,
    LabourAllocationBasis AllocationBasis,
    decimal AllocationRatio,
    decimal WorkDaysOrUnits,
    decimal? GrossWageAmount,
    decimal? EmployerSocialInsuranceAmount,
    decimal? TotalAllocatedAmount,
    string? Notes
);

public sealed record ProjectLabourCostBatchDetailDto(
    ProjectLabourCostBatchDto Batch,
    IReadOnlyList<ProjectLabourCostLineDto> Lines,
    IReadOnlyList<ProjectCostBreakdownRowDto> ProjectBreakdown
);

public sealed record ProjectCostBreakdownRowDto(
    string? ProjectId,
    string ProjectCode,
    string ProjectName,
    bool IsUnallocated,
    int WorkerCount,
    decimal TotalWorkUnits,
    decimal? GrossWageAmount,
    decimal? EmployerSocialInsuranceAmount,
    decimal? TotalCost,
    decimal SharePercentage
);
