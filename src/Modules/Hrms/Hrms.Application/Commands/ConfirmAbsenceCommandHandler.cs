using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Confirms absence on a scheduled workday after enforcing staff operational branch scope.
/// </summary>
public sealed class ConfirmAbsenceCommandHandler
    : IRequestHandler<ConfirmAbsenceCommand, Result<string>>
{
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo;
    private readonly IStaffShiftAssignmentRepository _shiftAssignmentRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public ConfirmAbsenceCommandHandler(
        IStaffMemberRepository staffRepo,
        IAttendanceRecordRepository attendanceRepo,
        IStaffScheduleAssignmentRepository scheduleAssignmentRepo,
        IStaffShiftAssignmentRepository shiftAssignmentRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _staffRepo = staffRepo;
        _attendanceRepo = attendanceRepo;
        _scheduleAssignmentRepo = scheduleAssignmentRepo;
        _shiftAssignmentRepo = shiftAssignmentRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<string>> Handle(ConfirmAbsenceCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);

        if (string.IsNullOrWhiteSpace(req.Reason))
        {
            return Error.Validation("ReasonRequired", "Reason is required to confirm absence.");
        }

        var staffMemberId = _idEncryption.TryDecrypt(req.StaffMemberId);
        if (!staffMemberId.HasValue || staffMemberId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid staff member identifier.");
        }

        var staff = await _staffRepo.GetByIdAsync(staffMemberId.Value, ct);
        if (staff == null || staff.TenantId != tenantId || staff.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "Staff member not found or does not belong to your tenant."
            );
        }

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies confirming absence for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        var shift = await _shiftAssignmentRepo.GetByStaffMemberAndDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );
        var primarySchedule = await _scheduleAssignmentRepo.GetPrimaryForDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );

        bool isScheduled = shift != null;
        if (!isScheduled && primarySchedule?.WorkSchedule?.Days != null)
        {
            var dayConfig = primarySchedule.WorkSchedule.Days.FirstOrDefault(d =>
                d.DayOfWeek == req.Date.DayOfWeek
            );
            isScheduled = dayConfig != null && dayConfig.IsWorkingDay;
        }

        if (!isScheduled)
        {
            return Error.Validation(
                "NotScheduledWorkday",
                "Cannot confirm absence on a day that is not a defined scheduled workday or shift."
            );
        }

        var existing = await _attendanceRepo.GetByStaffMemberAndDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );
        if (existing != null)
        {
            existing.IsConfirmedAbsence = true;
            existing.ConfirmedAbsenceReason = req.Reason.Trim();
            existing.ConfirmedAbsenceByUserId = _currentUser.Id;
            existing.ConfirmedAbsenceAt = DateTimeOffset.UtcNow;
            existing.Status = AttendanceStatus.Absent;
            existing.TotalWorkedHours = 0;
            existing.LateMinutes = 0;
            existing.EarlyDepartureMinutes = 0;
            existing.IsLateWithinGrace = false;
            existing.IsLateExceedingGrace = false;
            existing.IsEarlyDepartureWithinGrace = false;
            existing.IsEarlyDepartureExceedingGrace = false;
            existing.RecordedOvertimeMinutes = 0;
            existing.IsManuallyCorrected = true;

            await _unitOfWork.SaveChangesAsync(ct);
            return Result<string>.Success(_idEncryption.Encrypt(existing.Id));
        }

        var record = new AttendanceRecord
        {
            TenantId = tenantId,
            StaffMemberId = staffMemberId.Value,
            Date = req.Date,
            TotalWorkedHours = 0,
            Status = AttendanceStatus.Absent,
            Source = AttendanceSource.Manual,
            WorkScheduleId = primarySchedule?.WorkScheduleId,
            ShiftTemplateId = shift?.ShiftTemplateId,
            IsConfirmedAbsence = true,
            ConfirmedAbsenceReason = req.Reason.Trim(),
            ConfirmedAbsenceByUserId = _currentUser.Id,
            ConfirmedAbsenceAt = DateTimeOffset.UtcNow,
            IsManuallyCorrected = true,
        };

        await _attendanceRepo.AddAsync(record, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(record.Id));
    }
}
