using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public record GetAttendanceRecordsQuery(
    DateOnly StartDate,
    DateOnly EndDate,
    Guid? BranchId = null,
    Guid? StaffMemberId = null
) : IQuery<Result<List<AttendanceRecordListResponse>>>;

public record GetAttendanceRecordByIdQuery(Guid Id) : IQuery<Result<AttendanceRecordResponse>>;

// ── Sprint 3: Queries ──

public record GetAttendanceCorrectionsQuery(Guid AttendanceRecordId) : IQuery<Result<List<AttendanceCorrectionHistoryDto>>>;

public record GetPeriodAttendanceSummaryQuery(
    DateOnly StartDate,
    DateOnly EndDate,
    Guid? BranchId = null,
    Guid? StaffMemberId = null
) : IQuery<Result<PeriodAttendanceReportResponse>>;
