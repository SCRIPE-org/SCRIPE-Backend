using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetAttendanceRecordsQueryHandler
    : IRequestHandler<GetAttendanceRecordsQuery, Result<List<AttendanceRecordListResponse>>>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetAttendanceRecordsQueryHandler(
        IAttendanceRecordRepository attendanceRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _attendanceRepo = attendanceRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<List<AttendanceRecordListResponse>>> Handle(
        GetAttendanceRecordsQuery query,
        CancellationToken ct
    )
    {
        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(query.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(query.BranchId);
            if (!branchId.HasValue || branchId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid branch filter identifier."
                );
            }

            if (
                !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branchId.Value,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "Access to attendance records in this branch is not authorized."
                );
            }
        }

        Guid? staffMemberId = null;
        if (!string.IsNullOrWhiteSpace(query.StaffMemberId))
        {
            staffMemberId = _idEncryption.TryDecrypt(query.StaffMemberId);
            if (!staffMemberId.HasValue || staffMemberId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid staff member filter identifier."
                );
            }
        }

        var records = await _attendanceRepo.GetByDateRangeAsync(
            query.StartDate,
            query.EndDate,
            branchId,
            staffMemberId,
            ct
        );

        var tenantRecords = records.Where(r => r.TenantId == _currentUser.TenantId).ToList();
        if (!branchId.HasValue)
        {
            var candidateBranches = tenantRecords
                .Where(r => r.StaffMember?.HomeBranchId is { } hb && hb != Guid.Empty)
                .Select(r => r.StaffMember!.HomeBranchId!.Value);
            var allowedBranches = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                _currentUser,
                candidateBranches,
                ct
            );
            if (allowedBranches is not null)
            {
                tenantRecords = tenantRecords
                    .Where(r =>
                        r.StaffMember?.HomeBranchId is { } hb && allowedBranches.Contains(hb)
                    )
                    .ToList();
            }
        }

        var descending = SortCriteriaHelper.IsDescending(query.SortDirection);
        IOrderedEnumerable<Domain.Entities.AttendanceRecord> ordered =
            SortCriteriaHelper.NormalizeKey(query.SortBy) switch
            {
                "date" => descending
                    ? tenantRecords.OrderByDescending(r => r.Date)
                    : tenantRecords.OrderBy(r => r.Date),
                "employeecode" => descending
                    ? tenantRecords.OrderByDescending(
                        r => r.StaffMember?.EmployeeCode ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase
                    )
                    : tenantRecords.OrderBy(
                        r => r.StaffMember?.EmployeeCode ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase
                    ),
                "staffmembername" => descending
                    ? tenantRecords.OrderByDescending(
                        r =>
                            r.StaffMember != null
                                ? $"{r.StaffMember.FirstName} {r.StaffMember.LastName}".Trim()
                                : string.Empty,
                        StringComparer.OrdinalIgnoreCase
                    )
                    : tenantRecords.OrderBy(
                        r =>
                            r.StaffMember != null
                                ? $"{r.StaffMember.FirstName} {r.StaffMember.LastName}".Trim()
                                : string.Empty,
                        StringComparer.OrdinalIgnoreCase
                    ),
                "checkintime" => descending
                    ? tenantRecords.OrderByDescending(r => r.CheckInTime)
                    : tenantRecords.OrderBy(r => r.CheckInTime),
                "checkouttime" => descending
                    ? tenantRecords.OrderByDescending(r => r.CheckOutTime)
                    : tenantRecords.OrderBy(r => r.CheckOutTime),
                "totalworkedhours" => descending
                    ? tenantRecords.OrderByDescending(r => r.TotalWorkedHours)
                    : tenantRecords.OrderBy(r => r.TotalWorkedHours),
                "lateminutes" => descending
                    ? tenantRecords.OrderByDescending(r => r.LateMinutes)
                    : tenantRecords.OrderBy(r => r.LateMinutes),
                "recordedovertimeminutes" => descending
                    ? tenantRecords.OrderByDescending(r => r.RecordedOvertimeMinutes)
                    : tenantRecords.OrderBy(r => r.RecordedOvertimeMinutes),
                "approvedovertimeminutes" => descending
                    ? tenantRecords.OrderByDescending(r => r.ApprovedOvertimeMinutes)
                    : tenantRecords.OrderBy(r => r.ApprovedOvertimeMinutes),
                "status" => descending
                    ? tenantRecords.OrderByDescending(r => r.Status)
                    : tenantRecords.OrderBy(r => r.Status),
                "source" => descending
                    ? tenantRecords.OrderByDescending(r => r.Source)
                    : tenantRecords.OrderBy(r => r.Source),
                "createdat" => descending
                    ? tenantRecords.OrderByDescending(r => r.CreatedAt)
                    : tenantRecords.OrderBy(r => r.CreatedAt),
                _ => tenantRecords
                    .OrderByDescending(r => r.Date)
                    .ThenBy(
                        r => r.StaffMember?.EmployeeCode ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase
                    ),
            };

        var list = ordered
            .ThenBy(r => r.Id)
            .Select(r => new AttendanceRecordListResponse(
                _idEncryption.Encrypt(r.Id),
                _idEncryption.Encrypt(r.StaffMemberId),
                r.StaffMember != null
                    ? $"{r.StaffMember.FirstName} {r.StaffMember.LastName}".Trim()
                    : "—",
                r.StaffMember?.EmployeeCode ?? "—",
                r.StaffMember?.HomeBranchId is { } hb ? _idEncryption.Encrypt(hb) : null,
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

public sealed class GetAttendanceRecordByIdQueryHandler
    : IRequestHandler<GetAttendanceRecordByIdQuery, Result<AttendanceRecordResponse>>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetAttendanceRecordByIdQueryHandler(
        IAttendanceRecordRepository attendanceRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _attendanceRepo = attendanceRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<AttendanceRecordResponse>> Handle(
        GetAttendanceRecordByIdQuery query,
        CancellationToken ct
    )
    {
        var id = _idEncryption.TryDecrypt(query.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid attendance record identifier.");
        }

        var r = await _attendanceRepo.GetByIdWithDetailsAsync(id.Value, ct);
        if (r == null || r.TenantId != _currentUser.TenantId || r.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Attendance record not found.");
        }

        if (
            r.StaffMember?.HomeBranchId is { } hb
            && hb != Guid.Empty
            && !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                _scopeResolver,
                _currentUser,
                hb,
                ct
            )
        )
        {
            return Error.Forbidden(
                "Access to attendance records in this branch is not authorized."
            );
        }

        var corrections = r
            .Corrections?.Select(c => new AttendanceCorrectionHistoryDto(
                _idEncryption.Encrypt(c.Id),
                _idEncryption.Encrypt(c.AttendanceRecordId),
                c.PreviousCheckInTime,
                c.PreviousCheckOutTime,
                c.NewCheckInTime,
                c.NewCheckOutTime,
                c.PreviousWorkedHours,
                c.NewWorkedHours,
                c.Reason,
                c.CorrectedByUserId is { } cbu ? _idEncryption.Encrypt(cbu) : null,
                c.CorrectedByUserName,
                c.CreatedAt
            ))
            .ToList();

        var res = new AttendanceRecordResponse(
            _idEncryption.Encrypt(r.Id),
            _idEncryption.Encrypt(r.StaffMemberId),
            r.StaffMember != null
                ? $"{r.StaffMember.FirstName} {r.StaffMember.LastName}".Trim()
                : "—",
            r.StaffMember?.EmployeeCode ?? "—",
            r.StaffMember?.HomeBranchId is { } staffHomeBranch
                ? _idEncryption.Encrypt(staffHomeBranch)
                : null,
            null,
            r.Date,
            r.CheckInTime,
            r.CheckOutTime,
            r.TotalWorkedHours,
            r.Source,
            r.Status,
            r.WorkScheduleId is { } ws ? _idEncryption.Encrypt(ws) : null,
            r.WorkSchedule?.Name,
            r.ShiftTemplateId is { } st ? _idEncryption.Encrypt(st) : null,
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
            r.OvertimeApprovedByUserId is { } oab ? _idEncryption.Encrypt(oab) : null,
            r.OvertimeApprovedAt,
            r.OvertimeApprovalNotes,
            r.IsConfirmedAbsence,
            r.ConfirmedAbsenceReason,
            r.ConfirmedAbsenceByUserId is { } cab ? _idEncryption.Encrypt(cab) : null,
            r.ConfirmedAbsenceAt,
            corrections,
            r.CreatedAt,
            r.ModifiedAt
        );

        return Result<AttendanceRecordResponse>.Success(res);
    }
}

public sealed class GetAttendanceCorrectionsQueryHandler
    : IRequestHandler<GetAttendanceCorrectionsQuery, Result<List<AttendanceCorrectionHistoryDto>>>
{
    private readonly IAttendanceRecordCorrectionRepository _correctionRepo;
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetAttendanceCorrectionsQueryHandler(
        IAttendanceRecordCorrectionRepository correctionRepo,
        IAttendanceRecordRepository attendanceRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _correctionRepo = correctionRepo;
        _attendanceRepo = attendanceRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<AttendanceCorrectionHistoryDto>>> Handle(
        GetAttendanceCorrectionsQuery query,
        CancellationToken ct
    )
    {
        var recordId = _idEncryption.TryDecrypt(query.AttendanceRecordId);
        if (!recordId.HasValue || recordId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid attendance record identifier.");
        }

        var record = await _attendanceRepo.GetByIdAsync(recordId.Value, ct);
        if (record == null || record.TenantId != _currentUser.TenantId || record.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Attendance record not found.");
        }

        var corrections = await _correctionRepo.GetByAttendanceRecordIdAsync(recordId.Value, ct);

        var rawList = corrections
            .Where(c => c.TenantId == _currentUser.TenantId)
            .Select(c => new AttendanceCorrectionHistoryDto(
                _idEncryption.Encrypt(c.Id),
                _idEncryption.Encrypt(c.AttendanceRecordId),
                c.PreviousCheckInTime,
                c.PreviousCheckOutTime,
                c.NewCheckInTime,
                c.NewCheckOutTime,
                c.PreviousWorkedHours,
                c.NewWorkedHours,
                c.Reason,
                c.CorrectedByUserId is { } cbu ? _idEncryption.Encrypt(cbu) : null,
                c.CorrectedByUserName,
                c.CreatedAt
            ))
            .ToList();

        var descending = SortCriteriaHelper.IsDescending(query.SortDirection);
        IOrderedEnumerable<AttendanceCorrectionHistoryDto> orderedCorrections =
            SortCriteriaHelper.NormalizeKey(query.SortBy) switch
            {
                "createdat" => descending
                    ? rawList.OrderByDescending(c => c.CreatedAt)
                    : rawList.OrderBy(c => c.CreatedAt),
                "previousworkedhours" => descending
                    ? rawList.OrderByDescending(c => c.PreviousWorkedHours)
                    : rawList.OrderBy(c => c.PreviousWorkedHours),
                "newworkedhours" => descending
                    ? rawList.OrderByDescending(c => c.NewWorkedHours)
                    : rawList.OrderBy(c => c.NewWorkedHours),
                "reason" => descending
                    ? rawList.OrderByDescending(c => c.Reason, StringComparer.OrdinalIgnoreCase)
                    : rawList.OrderBy(c => c.Reason, StringComparer.OrdinalIgnoreCase),
                _ => rawList.OrderByDescending(c => c.CreatedAt),
            };

        var list = orderedCorrections.ThenBy(c => c.Id, StringComparer.Ordinal).ToList();

        return Result<List<AttendanceCorrectionHistoryDto>>.Success(list);
    }
}

public sealed class GetPeriodAttendanceSummaryQueryHandler
    : IRequestHandler<GetPeriodAttendanceSummaryQuery, Result<PeriodAttendanceReportResponse>>
{
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo;
    private readonly IStaffShiftAssignmentRepository _shiftAssignmentRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public GetPeriodAttendanceSummaryQueryHandler(
        IStaffMemberRepository staffRepo,
        IAttendanceRecordRepository attendanceRepo,
        IStaffScheduleAssignmentRepository scheduleAssignmentRepo,
        IStaffShiftAssignmentRepository shiftAssignmentRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _staffRepo = staffRepo;
        _attendanceRepo = attendanceRepo;
        _scheduleAssignmentRepo = scheduleAssignmentRepo;
        _shiftAssignmentRepo = shiftAssignmentRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<PeriodAttendanceReportResponse>> Handle(
        GetPeriodAttendanceSummaryQuery query,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (query.StartDate > query.EndDate)
        {
            return Error.Validation("InvalidDateRange", "StartDate cannot be after EndDate.");
        }

        Guid? branchId = null;
        if (!string.IsNullOrWhiteSpace(query.BranchId))
        {
            branchId = _idEncryption.TryDecrypt(query.BranchId);
            if (!branchId.HasValue || branchId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid branch filter identifier."
                );
            }

            if (
                !await HrmsBranchScopeHelper.CanAccessExplicitBranchAsync(
                    _scopeResolver,
                    _currentUser,
                    branchId.Value,
                    ct
                )
            )
            {
                return Error.Forbidden(
                    "Access to attendance summary in this branch is not authorized."
                );
            }
        }

        Guid? staffMemberId = null;
        if (!string.IsNullOrWhiteSpace(query.StaffMemberId))
        {
            staffMemberId = _idEncryption.TryDecrypt(query.StaffMemberId);
            if (!staffMemberId.HasValue || staffMemberId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    "Invalid staff member filter identifier."
                );
            }
        }

        // Fetch staff members in tenant
        var allStaff = await _staffRepo.FindAsync(
            s => !s.IsDeleted && s.TenantId == tenantId && s.IsActive,
            ct
        );
        if (branchId.HasValue)
        {
            allStaff = allStaff.Where(s => s.HomeBranchId == branchId.Value).ToList();
        }
        else
        {
            var candidateBranches = allStaff
                .Where(s => s.HomeBranchId.HasValue && s.HomeBranchId.Value != Guid.Empty)
                .Select(s => s.HomeBranchId!.Value);
            var allowedBranches = await HrmsBranchScopeHelper.ResolveAccessibleBranchesAsync(
                _scopeResolver,
                _currentUser,
                candidateBranches,
                ct
            );
            if (allowedBranches is not null)
            {
                allStaff = allStaff
                    .Where(s =>
                        s.HomeBranchId.HasValue && allowedBranches.Contains(s.HomeBranchId.Value)
                    )
                    .ToList();
            }
        }
        if (staffMemberId.HasValue)
        {
            allStaff = allStaff.Where(s => s.Id == staffMemberId.Value).ToList();
        }

        var allRecords = await _attendanceRepo.GetByDateRangeAsync(
            query.StartDate,
            query.EndDate,
            branchId,
            staffMemberId,
            ct
        );
        var tenantRecords = allRecords.Where(r => r.TenantId == tenantId).ToList();

        var summaries = new List<PeriodAttendanceStaffSummaryDto>();

        foreach (var staff in allStaff)
        {
            var staffRecords = tenantRecords.Where(r => r.StaffMemberId == staff.Id).ToList();
            var shiftAssignments = await _shiftAssignmentRepo.GetByStaffMemberAndDateRangeAsync(
                staff.Id,
                query.StartDate,
                query.EndDate,
                ct
            );
            var scheduleAssignments = await _scheduleAssignmentRepo.GetByStaffMemberIdAsync(
                staff.Id,
                ct
            );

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
                        if (dur < 0)
                            dur += 24m; // Overnight custom shift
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
                    .Where(a =>
                        a.IsPrimary
                        && a.EffectiveStartDate <= d
                        && (!a.EffectiveEndDate.HasValue || a.EffectiveEndDate.Value >= d)
                    )
                    .OrderByDescending(a => a.EffectiveStartDate)
                    .FirstOrDefault();

                if (schedAssign?.WorkSchedule?.Days != null)
                {
                    var dayConfig = schedAssign.WorkSchedule.Days.FirstOrDefault(cfg =>
                        cfg.DayOfWeek == d.DayOfWeek
                    );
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
            int incompleteDays = staffRecords.Count(r =>
                r.Status == AttendanceStatus.Incomplete && !r.IsConfirmedAbsence
            );
            int confirmedAbsences = staffRecords.Count(r => r.IsConfirmedAbsence);
            decimal totalWorked = staffRecords.Sum(r => r.TotalWorkedHours);
            int overtimeRecorded = staffRecords.Sum(r => r.RecordedOvertimeMinutes);
            int overtimeApproved = staffRecords.Sum(r => r.ApprovedOvertimeMinutes);
            int reviewRequired = staffRecords.Count(r =>
                r.Status == AttendanceStatus.NeedsReview
                || (r.Status == AttendanceStatus.Incomplete && !r.IsConfirmedAbsence)
            );

            var variance = totalWorked - expectedWorkHours;

            summaries.Add(
                new PeriodAttendanceStaffSummaryDto(
                    _idEncryption.Encrypt(staff.Id),
                    $"{staff.FirstName} {staff.LastName}".Trim(),
                    staff.EmployeeCode,
                    staff.HomeBranchId is { } hb ? _idEncryption.Encrypt(hb) : null,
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
                )
            );
        }

        var descending = SortCriteriaHelper.IsDescending(query.SortDirection);
        IOrderedEnumerable<PeriodAttendanceStaffSummaryDto> orderedSummaries =
            SortCriteriaHelper.NormalizeKey(query.SortBy) switch
            {
                "employeecode" => descending
                    ? summaries.OrderByDescending(
                        s => s.EmployeeCode,
                        StringComparer.OrdinalIgnoreCase
                    )
                    : summaries.OrderBy(s => s.EmployeeCode, StringComparer.OrdinalIgnoreCase),
                "staffmembername" => descending
                    ? summaries.OrderByDescending(
                        s => s.StaffMemberName,
                        StringComparer.OrdinalIgnoreCase
                    )
                    : summaries.OrderBy(s => s.StaffMemberName, StringComparer.OrdinalIgnoreCase),
                "scheduleddayscount" => descending
                    ? summaries.OrderByDescending(s => s.ScheduledDaysCount)
                    : summaries.OrderBy(s => s.ScheduledDaysCount),
                "presentdayscount" => descending
                    ? summaries.OrderByDescending(s => s.PresentDaysCount)
                    : summaries.OrderBy(s => s.PresentDaysCount),
                "latedayscount" => descending
                    ? summaries.OrderByDescending(s => s.LateDaysCount)
                    : summaries.OrderBy(s => s.LateDaysCount),
                "totalworkedhours" => descending
                    ? summaries.OrderByDescending(s => s.TotalWorkedHours)
                    : summaries.OrderBy(s => s.TotalWorkedHours),
                "expectedworkhours" => descending
                    ? summaries.OrderByDescending(s => s.ExpectedWorkHours)
                    : summaries.OrderBy(s => s.ExpectedWorkHours),
                "hoursvariance" => descending
                    ? summaries.OrderByDescending(s => s.HoursVariance)
                    : summaries.OrderBy(s => s.HoursVariance),
                "recordedovertimeminutes" => descending
                    ? summaries.OrderByDescending(s => s.RecordedOvertimeMinutes)
                    : summaries.OrderBy(s => s.RecordedOvertimeMinutes),
                "approvedovertimeminutes" => descending
                    ? summaries.OrderByDescending(s => s.ApprovedOvertimeMinutes)
                    : summaries.OrderBy(s => s.ApprovedOvertimeMinutes),
                "reviewrequiredcount" => descending
                    ? summaries.OrderByDescending(s => s.ReviewRequiredCount)
                    : summaries.OrderBy(s => s.ReviewRequiredCount),
                _ => summaries.OrderBy(s => s.EmployeeCode, StringComparer.OrdinalIgnoreCase),
            };
        var sortedSummaries = orderedSummaries
            .ThenBy(s => s.StaffMemberId, StringComparer.Ordinal)
            .ToList();

        var totalWorkedHours = summaries.Sum(s => s.TotalWorkedHours);
        var totalExpectedHours = summaries.Sum(s => s.ExpectedWorkHours);
        var totalVariance = totalWorkedHours - totalExpectedHours;
        var totalOvertimeRecorded = summaries.Sum(s => s.RecordedOvertimeMinutes);
        var totalOvertimeApproved = summaries.Sum(s => s.ApprovedOvertimeMinutes);

        var report = new PeriodAttendanceReportResponse(
            query.StartDate,
            query.EndDate,
            sortedSummaries.Count,
            totalWorkedHours,
            totalExpectedHours,
            totalVariance,
            totalOvertimeRecorded,
            totalOvertimeApproved,
            sortedSummaries
        );

        return Result<PeriodAttendanceReportResponse>.Success(report);
    }
}

public sealed class PreviewHrmsAttendanceBatchQueryHandler
    : IRequestHandler<PreviewHrmsAttendanceBatchQuery, Result<CsvAttendanceImportPreviewResponse>>
{
    private readonly IHrmsAttendanceBatchPreviewService _previewService;

    public PreviewHrmsAttendanceBatchQueryHandler(IHrmsAttendanceBatchPreviewService previewService)
    {
        _previewService = previewService;
    }

    public Task<Result<CsvAttendanceImportPreviewResponse>> Handle(
        PreviewHrmsAttendanceBatchQuery query,
        CancellationToken ct
    ) => _previewService.PreviewCsvAsync(query.CsvContent, query.DefaultTimezone, ct);
}
