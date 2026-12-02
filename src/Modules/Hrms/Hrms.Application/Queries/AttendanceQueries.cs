using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public record GetAttendanceRecordsQuery(
    DateOnly StartDate,
    DateOnly EndDate,
    string? BranchId = null,
    string? StaffMemberId = null
) : IQuery<Result<List<AttendanceRecordListResponse>>>;

public record GetAttendanceRecordByIdQuery(string Id) : IQuery<Result<AttendanceRecordResponse>>;

// ── Sprint 3: Queries ──

public record GetAttendanceCorrectionsQuery(string AttendanceRecordId) : IQuery<Result<List<AttendanceCorrectionHistoryDto>>>;

public record GetPeriodAttendanceSummaryQuery(
    DateOnly StartDate,
    DateOnly EndDate,
    string? BranchId = null,
    string? StaffMemberId = null
) : IQuery<Result<PeriodAttendanceReportResponse>>;
