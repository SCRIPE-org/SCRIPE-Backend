using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

public record AttendanceRecordResponse(
    string Id,
    string StaffMemberId,
    string StaffMemberName,
    string EmployeeCode,
    string? HomeBranchId,
    string? HomeBranchName,
    DateOnly Date,
    DateTimeOffset? CheckInTime,
    DateTimeOffset? CheckOutTime,
    decimal TotalWorkedHours,
    AttendanceSource Source,
    AttendanceStatus Status,
    string? WorkScheduleId,
    string? WorkScheduleName,
    string? ShiftTemplateId,
    string? ShiftTemplateName,
    string Timezone,
    string? ExternalRowKey,
    string? Notes,
    bool IsManuallyCorrected,
    // Sprint 3 - Lateness & Deviations
    int LateMinutes,
    int EarlyDepartureMinutes,
    bool IsLateWithinGrace,
    bool IsLateExceedingGrace,
    bool IsEarlyDepartureWithinGrace,
    bool IsEarlyDepartureExceedingGrace,
    // Sprint 3 - Overtime
    int RecordedOvertimeMinutes,
    int ApprovedOvertimeMinutes,
    bool IsOvertimeApproved,
    string? OvertimeApprovedByUserId,
    DateTimeOffset? OvertimeApprovedAt,
    string? OvertimeApprovalNotes,
    // Sprint 3 - Confirmed Absence
    bool IsConfirmedAbsence,
    string? ConfirmedAbsenceReason,
    string? ConfirmedAbsenceByUserId,
    DateTimeOffset? ConfirmedAbsenceAt,
    List<AttendanceCorrectionHistoryDto>? Corrections,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public record AttendanceRecordListResponse(
    string Id,
    string StaffMemberId,
    string StaffMemberName,
    string EmployeeCode,
    string? HomeBranchId,
    string? HomeBranchName,
    DateOnly Date,
    DateTimeOffset? CheckInTime,
    DateTimeOffset? CheckOutTime,
    decimal TotalWorkedHours,
    AttendanceSource Source,
    AttendanceStatus Status,
    string? ShiftOrScheduleName,
    string Timezone,
    bool IsManuallyCorrected,
    // Sprint 3 summary fields
    int LateMinutes,
    int EarlyDepartureMinutes,
    bool IsLateExceedingGrace,
    bool IsEarlyDepartureExceedingGrace,
    int RecordedOvertimeMinutes,
    int ApprovedOvertimeMinutes,
    bool IsOvertimeApproved,
    bool IsConfirmedAbsence
);

public record CreateManualAttendancePunchRequest(
    string StaffMemberId,
    DateOnly Date,
    DateTimeOffset? CheckInTime,
    DateTimeOffset? CheckOutTime,
    string? ShiftTemplateId = null,
    string Timezone = "UTC",
    string? Notes = null
);

public record UpdateAttendancePunchRequest(
    DateTimeOffset? CheckInTime,
    DateTimeOffset? CheckOutTime,
    AttendanceStatus? Status = null,
    string? Notes = null
);

public record SubmitAttendanceCorrectionRequest(
    DateTimeOffset? NewCheckInTime,
    DateTimeOffset? NewCheckOutTime,
    string Reason
);

public record ApproveOvertimeRequest(
    int ApprovedMinutes,
    string? Notes = null,
    EgyptianOvertimeCategory? OvertimeCategory = null
);

public record ConfirmAbsenceRequest(string StaffMemberId, DateOnly Date, string Reason);

public record AttendanceCorrectionHistoryDto(
    string Id,
    string AttendanceRecordId,
    DateTimeOffset? PreviousCheckInTime,
    DateTimeOffset? PreviousCheckOutTime,
    DateTimeOffset? NewCheckInTime,
    DateTimeOffset? NewCheckOutTime,
    decimal PreviousWorkedHours,
    decimal NewWorkedHours,
    string Reason,
    string? CorrectedByUserId,
    string? CorrectedByUserName,
    DateTime CreatedAt
);

public record PeriodAttendanceStaffSummaryDto(
    string StaffMemberId,
    string StaffMemberName,
    string EmployeeCode,
    string? HomeBranchId,
    string? HomeBranchName,
    int ScheduledDaysCount,
    int PresentDaysCount,
    int LateDaysCount,
    int EarlyDepartureDaysCount,
    int IncompleteDaysCount,
    int ConfirmedAbsenceDaysCount,
    decimal TotalWorkedHours,
    decimal ExpectedWorkHours,
    decimal HoursVariance,
    int RecordedOvertimeMinutes,
    int ApprovedOvertimeMinutes,
    int ReviewRequiredCount
);

public record PeriodAttendanceReportResponse(
    DateOnly StartDate,
    DateOnly EndDate,
    int TotalStaffCount,
    decimal TotalHoursWorked,
    decimal TotalHoursExpected,
    decimal TotalHoursVariance,
    int TotalOvertimeMinutesRecorded,
    int TotalOvertimeMinutesApproved,
    List<PeriodAttendanceStaffSummaryDto> Summaries
);

public record CsvAttendanceImportRowDto(
    int RowIndex,
    string EmployeeCode,
    string Date, // YYYY-MM-DD
    string? CheckInTime, // HH:mm or ISO
    string? CheckOutTime, // HH:mm or ISO
    string? Timezone,
    string? ExternalRowKey
);

public record CsvAttendanceRowEvaluation(
    int RowIndex,
    string EmployeeCode,
    string? StaffMemberName,
    string? StaffMemberId,
    DateOnly? Date,
    DateTimeOffset? CheckInTime,
    DateTimeOffset? CheckOutTime,
    decimal TotalWorkedHours,
    AttendanceStatus Status,
    bool IsValid,
    bool IsDuplicate,
    bool IsConflict,
    string? ErrorMessage
);

public record CsvAttendanceImportPreviewResponse(
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    int DuplicateRows,
    int ConflictRows,
    List<CsvAttendanceRowEvaluation> Rows
);

public record CsvAttendanceImportResultResponse(
    int ProcessedCount,
    int CreatedCount,
    int UpdatedCount,
    int SkippedCount,
    List<string> Errors
);

public record ImportAttendanceCsvRequest(
    string CsvContent,
    string DefaultTimezone = "UTC",
    bool OverwriteExistingNonCorrected = false
);
