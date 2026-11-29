using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public class GetAttendanceRecordsQueryHandler : IRequestHandler<GetAttendanceRecordsQuery, Result<List<AttendanceRecordListResponse>>>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly ICurrentUser _currentUser;

    public GetAttendanceRecordsQueryHandler(
        IAttendanceRecordRepository attendanceRepo,
        ICurrentUser currentUser)
    {
        _attendanceRepo = attendanceRepo;
        _currentUser = currentUser;
    }

    public async Task<Result<List<AttendanceRecordListResponse>>> Handle(GetAttendanceRecordsQuery query, CancellationToken ct)
    {
        var records = await _attendanceRepo.GetByDateRangeAsync(
            query.StartDate,
            query.EndDate,
            query.BranchId,
            query.StaffMemberId,
            ct);

        var list = records
            .Where(r => r.TenantId == _currentUser.TenantId)
            .Select(r => new AttendanceRecordListResponse(
                r.Id,
                r.StaffMemberId,
                r.StaffMember != null ? $"{r.StaffMember.FirstName} {r.StaffMember.LastName}".Trim() : "—",
                r.StaffMember?.EmployeeCode ?? "—",
                r.StaffMember?.HomeBranchId,
                null,
                r.Date,
                r.CheckInTime,
                r.CheckOutTime,
                r.TotalWorkedHours,
                r.Source,
                r.Status,
                r.ShiftTemplate?.Name ?? r.WorkSchedule?.Name ?? "—",
                r.Timezone,
                r.IsManuallyCorrected,
                r.LateMinutes,
                r.EarlyDepartureMinutes,
                r.IsLateExceedingGrace,
                r.IsEarlyDepartureExceedingGrace,
                r.RecordedOvertimeMinutes,
                r.ApprovedOvertimeMinutes,
                r.IsOvertimeApproved,
                r.IsConfirmedAbsence
            ))
            .ToList();

        return Result<List<AttendanceRecordListResponse>>.Success(list);
    }
}

public class GetAttendanceRecordByIdQueryHandler : IRequestHandler<GetAttendanceRecordByIdQuery, Result<AttendanceRecordResponse>>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly ICurrentUser _currentUser;

    public GetAttendanceRecordByIdQueryHandler(
        IAttendanceRecordRepository attendanceRepo,
        ICurrentUser currentUser)
    {
        _attendanceRepo = attendanceRepo;
        _currentUser = currentUser;
    }

    public async Task<Result<AttendanceRecordResponse>> Handle(GetAttendanceRecordByIdQuery query, CancellationToken ct)
    {
        var r = await _attendanceRepo.GetByIdWithDetailsAsync(query.Id, ct);
        if (r == null || r.TenantId != _currentUser.TenantId || r.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Attendance record not found.");
        }

        var corrections = r.Corrections?
            .Select(c => new AttendanceCorrectionHistoryDto(
                c.Id,
                c.AttendanceRecordId,
                c.PreviousCheckInTime,
                c.PreviousCheckOutTime,
                c.NewCheckInTime,
                c.NewCheckOutTime,
                c.PreviousWorkedHours,
                c.NewWorkedHours,
                c.Reason,
                c.CorrectedByUserId,
                c.CorrectedByUserName,
                c.CreatedAt
            ))
            .ToList();

        var res = new AttendanceRecordResponse(
            r.Id,
            r.StaffMemberId,
            r.StaffMember != null ? $"{r.StaffMember.FirstName} {r.StaffMember.LastName}".Trim() : "—",
            r.StaffMember?.EmployeeCode ?? "—",
            r.StaffMember?.HomeBranchId,
            null,
            r.Date,
            r.CheckInTime,
            r.CheckOutTime,
            r.TotalWorkedHours,
            r.Source,
            r.Status,
            r.WorkScheduleId,
            r.WorkSchedule?.Name,
            r.ShiftTemplateId,
            r.ShiftTemplate?.Name,
            r.Timezone,
            r.ExternalRowKey,
            r.Notes,
            r.IsManuallyCorrected,
            r.LateMinutes,
            r.EarlyDepartureMinutes,
            r.IsLateWithinGrace,
            r.IsLateExceedingGrace,
            r.IsEarlyDepartureWithinGrace,
            r.IsEarlyDepartureExceedingGrace,
            r.RecordedOvertimeMinutes,
            r.ApprovedOvertimeMinutes,
            r.IsOvertimeApproved,
            r.OvertimeApprovedByUserId,
            r.OvertimeApprovedAt,
            r.OvertimeApprovalNotes,
            r.IsConfirmedAbsence,
            r.ConfirmedAbsenceReason,
            r.ConfirmedAbsenceByUserId,
            r.ConfirmedAbsenceAt,
            corrections,
            r.CreatedAt,
            r.ModifiedAt
        );

        return Result<AttendanceRecordResponse>.Success(res);
    }
}

public class GetAttendanceCorrectionsQueryHandler : IRequestHandler<GetAttendanceCorrectionsQuery, Result<List<AttendanceCorrectionHistoryDto>>>
{
    private readonly IAttendanceRecordCorrectionRepository _correctionRepo;
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly ICurrentUser _currentUser;

    public GetAttendanceCorrectionsQueryHandler(
        IAttendanceRecordCorrectionRepository correctionRepo,
        IAttendanceRecordRepository attendanceRepo,
        ICurrentUser currentUser)
    {
        _correctionRepo = correctionRepo;
        _attendanceRepo = attendanceRepo;
        _currentUser = currentUser;
    }

    public async Task<Result<List<AttendanceCorrectionHistoryDto>>> Handle(GetAttendanceCorrectionsQuery query, CancellationToken ct)
    {
        var record = await _attendanceRepo.GetByIdAsync(query.AttendanceRecordId, ct);
        if (record == null || record.TenantId != _currentUser.TenantId || record.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Attendance record not found.");
        }

        var corrections = await _correctionRepo.GetByAttendanceRecordIdAsync(query.AttendanceRecordId, ct);

        var list = corrections
            .Where(c => c.TenantId == _currentUser.TenantId)
            .Select(c => new AttendanceCorrectionHistoryDto(
                c.Id,
                c.AttendanceRecordId,
                c.PreviousCheckInTime,
                c.PreviousCheckOutTime,
                c.NewCheckInTime,
                c.NewCheckOutTime,
                c.PreviousWorkedHours,
                c.NewWorkedHours,
                c.Reason,
                c.CorrectedByUserId,
                c.CorrectedByUserName,
                c.CreatedAt
            ))
            .ToList();

        return Result<List<AttendanceCorrectionHistoryDto>>.Success(list);
    }
}

public class GetPeriodAttendanceSummaryQueryHandler : IRequestHandler<GetPeriodAttendanceSummaryQuery, Result<PeriodAttendanceReportResponse>>
{
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo;
    private readonly IStaffShiftAssignmentRepository _shiftAssignmentRepo;
    private readonly ICurrentUser _currentUser;

    public GetPeriodAttendanceSummaryQueryHandler(
        IStaffMemberRepository staffRepo,
        IAttendanceRecordRepository attendanceRepo,
        IStaffScheduleAssignmentRepository scheduleAssignmentRepo,
        IStaffShiftAssignmentRepository shiftAssignmentRepo,
        ICurrentUser currentUser)
    {
        _staffRepo = staffRepo;
        _attendanceRepo = attendanceRepo;
        _scheduleAssignmentRepo = scheduleAssignmentRepo;
        _shiftAssignmentRepo = shiftAssignmentRepo;
        _currentUser = currentUser;
    }

    public async Task<Result<PeriodAttendanceReportResponse>> Handle(GetPeriodAttendanceSummaryQuery query, CancellationToken ct)
    {
        var tenantId = _currentUser.TenantId;
        if (query.StartDate > query.EndDate)
        {
            return Error.Validation("InvalidDateRange", "StartDate cannot be after EndDate.");
        }

        // Fetch staff members in tenant
        var allStaff = await _staffRepo.FindAsync(s => !s.IsDeleted && s.TenantId == tenantId && s.IsActive, ct);
        if (query.BranchId.HasValue)
        {
            allStaff = allStaff.Where(s => s.HomeBranchId == query.BranchId.Value).ToList();
        }
        if (query.StaffMemberId.HasValue)
        {
            allStaff = allStaff.Where(s => s.Id == query.StaffMemberId.Value).ToList();
        }

        var allRecords = await _attendanceRepo.GetByDateRangeAsync(query.StartDate, query.EndDate, query.BranchId, query.StaffMemberId, ct);
        var tenantRecords = allRecords.Where(r => r.TenantId == tenantId).ToList();

        var summaries = new List<PeriodAttendanceStaffSummaryDto>();

        foreach (var staff in allStaff)
        {
            var staffRecords = tenantRecords.Where(r => r.StaffMemberId == staff.Id).ToList();
            var shiftAssignments = await _shiftAssignmentRepo.GetByStaffMemberAndDateRangeAsync(staff.Id, query.StartDate, query.EndDate, ct);
            var scheduleAssignments = await _scheduleAssignmentRepo.GetByStaffMemberIdAsync(staff.Id, ct);

            int scheduledDaysCount = 0;
            decimal expectedWorkHours = 0m;

            for (var d = query.StartDate; d <= query.EndDate; d = d.AddDays(1))
            {
                var shift = shiftAssignments.FirstOrDefault(s => s.Date == d);
                if (shift != null)
                {
                    decimal dur = 0m;
                    if (shift.CustomStartTime.HasValue && shift.CustomEndTime.HasValue)
                    {
                        var diff = shift.CustomEndTime.Value - shift.CustomStartTime.Value;
                        dur = Math.Round((decimal)diff.TotalHours, 2);
                        if (dur < 0) dur += 24m; // Overnight custom shift
                    }
                    else
                    {
                        dur = shift.ShiftTemplate?.DurationHours ?? 0m;
                    }

                    if (dur > 0)
                    {
                        scheduledDaysCount++;
                        expectedWorkHours += dur;
                        continue;
                    }
                }

                // Primary schedule for day d
                var schedAssign = scheduleAssignments
                    .Where(a => a.IsPrimary && a.EffectiveStartDate <= d && (!a.EffectiveEndDate.HasValue || a.EffectiveEndDate.Value >= d))
                    .OrderByDescending(a => a.EffectiveStartDate)
                    .FirstOrDefault();

                if (schedAssign?.WorkSchedule?.Days != null)
                {
                    var dayConfig = schedAssign.WorkSchedule.Days.FirstOrDefault(cfg => cfg.DayOfWeek == d.DayOfWeek);
                    if (dayConfig != null && dayConfig.IsWorkingDay)
                    {
                        scheduledDaysCount++;
                        expectedWorkHours += dayConfig.ExpectedHours;
                    }
                }
            }

            int presentDays = staffRecords.Count(r => r.Status == AttendanceStatus.Present);
            int lateDays = staffRecords.Count(r => r.LateMinutes > 0);
            int earlyDays = staffRecords.Count(r => r.EarlyDepartureMinutes > 0);
            int incompleteDays = staffRecords.Count(r => r.Status == AttendanceStatus.Incomplete && !r.IsConfirmedAbsence);
            int confirmedAbsences = staffRecords.Count(r => r.IsConfirmedAbsence);
            decimal totalWorked = staffRecords.Sum(r => r.TotalWorkedHours);
            int overtimeRecorded = staffRecords.Sum(r => r.RecordedOvertimeMinutes);
            int overtimeApproved = staffRecords.Sum(r => r.ApprovedOvertimeMinutes);
            int reviewRequired = staffRecords.Count(r => r.Status == AttendanceStatus.NeedsReview || (r.Status == AttendanceStatus.Incomplete && !r.IsConfirmedAbsence));

            var variance = totalWorked - expectedWorkHours;

            summaries.Add(new PeriodAttendanceStaffSummaryDto(
                staff.Id,
                $"{staff.FirstName} {staff.LastName}".Trim(),
                staff.EmployeeCode,
                staff.HomeBranchId,
                null,
                scheduledDaysCount,
                presentDays,
                lateDays,
                earlyDays,
                incompleteDays,
                confirmedAbsences,
                totalWorked,
                expectedWorkHours,
                variance,
                overtimeRecorded,
                overtimeApproved,
                reviewRequired
            ));
        }

        var totalWorkedHours = summaries.Sum(s => s.TotalWorkedHours);
        var totalExpectedHours = summaries.Sum(s => s.ExpectedWorkHours);
        var totalVariance = totalWorkedHours - totalExpectedHours;
        var totalOvertimeRecorded = summaries.Sum(s => s.RecordedOvertimeMinutes);
        var totalOvertimeApproved = summaries.Sum(s => s.ApprovedOvertimeMinutes);

        var report = new PeriodAttendanceReportResponse(
            query.StartDate,
            query.EndDate,
            summaries.Count,
            totalWorkedHours,
            totalExpectedHours,
            totalVariance,
            totalOvertimeRecorded,
            totalOvertimeApproved,
            summaries
        );

        return Result<PeriodAttendanceReportResponse>.Success(report);
    }
}
