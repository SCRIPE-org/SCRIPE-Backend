using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Common;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Submits a manual attendance correction after verifying tenant and staff operational branch scope.
/// </summary>
public sealed class SubmitAttendanceCorrectionCommandHandler
    : IRequestHandler<SubmitAttendanceCorrectionCommand, Result>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IShiftTemplateRepository _shiftTemplateRepo;
    private readonly IWorkScheduleRepository _workScheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IStaffMemberRepository? _staffRepo;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public SubmitAttendanceCorrectionCommandHandler(
        IAttendanceRecordRepository attendanceRepo,
        IShiftTemplateRepository shiftTemplateRepo,
        IWorkScheduleRepository workScheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IStaffMemberRepository? staffRepo = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _attendanceRepo = attendanceRepo;
        _shiftTemplateRepo = shiftTemplateRepo;
        _workScheduleRepo = workScheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _staffRepo = staffRepo;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(
        SubmitAttendanceCorrectionCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        if (string.IsNullOrWhiteSpace(req.Reason))
        {
            return Error.Validation(
                "ReasonRequired",
                "A reason for attendance correction is strictly required for audit trace."
            );
        }

        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid attendance record identifier.");
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        var record = await _attendanceRepo.GetByIdWithDetailsAsync(id.Value, ct);
        if (record == null || record.TenantId != tenantId || record.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Attendance record not found.");
        }

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepo,
            _scopeResolver,
            _currentUser,
            record.StaffMemberId,
            ct,
            ErrorCodes.NotFound,
            "Operational branch scope denies correcting this attendance record."
        );
        if (staffAccess.IsFailure)
        {
            return staffAccess.Error;
        }

        var prevCheckIn = record.CheckInTime;
        var prevCheckOut = record.CheckOutTime;
        var prevWorkedHours = record.TotalWorkedHours;

        var newCheckIn = req.NewCheckInTime?.ToUniversalTime();
        var newCheckOut = req.NewCheckOutTime?.ToUniversalTime();

        record.CheckInTime = newCheckIn;
        record.CheckOutTime = newCheckOut;
        record.IsManuallyCorrected = true;

        ShiftTemplate? shift = record.ShiftTemplate;
        if (shift == null && record.ShiftTemplateId.HasValue)
        {
            shift = await _shiftTemplateRepo.GetByIdAsync(record.ShiftTemplateId.Value, ct);
        }
        WorkSchedule? schedule = record.WorkSchedule;
        if (schedule == null && record.WorkScheduleId.HasValue)
        {
            schedule = await _workScheduleRepo.GetByIdAsync(record.WorkScheduleId.Value, ct);
        }

        AttendancePolicyCalculator.ApplyPolicy(record, shift, schedule);

        var correction = new AttendanceRecordCorrection
        {
            TenantId = tenantId,
            AttendanceRecordId = record.Id,
            PreviousCheckInTime = prevCheckIn?.ToUniversalTime(),
            PreviousCheckOutTime = prevCheckOut?.ToUniversalTime(),
            NewCheckInTime = newCheckIn,
            NewCheckOutTime = newCheckOut,
            PreviousWorkedHours = prevWorkedHours,
            NewWorkedHours = record.TotalWorkedHours,
            Reason = req.Reason.Trim(),
            CorrectedByUserId = _currentUser.Id,
            CorrectedByUserName = _currentUser.Username,
        };

        record.Corrections.Add(correction);

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

/// <summary>
/// Approves recorded overtime after verifying tenant and staff operational branch scope.
/// </summary>
public sealed class ApproveOvertimeCommandHandler : IRequestHandler<ApproveOvertimeCommand, Result>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IStaffMemberRepository? _staffRepo;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public ApproveOvertimeCommandHandler(
        IAttendanceRecordRepository attendanceRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IStaffMemberRepository? staffRepo = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _attendanceRepo = attendanceRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _staffRepo = staffRepo;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(ApproveOvertimeCommand command, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid attendance record identifier.");
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        var record = await _attendanceRepo.GetByIdAsync(id.Value, ct);
        if (record == null || record.TenantId != tenantId || record.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Attendance record not found.");
        }

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepo,
            _scopeResolver,
            _currentUser,
            record.StaffMemberId,
            ct,
            ErrorCodes.NotFound,
            "Operational branch scope denies approving overtime for this attendance record."
        );
        if (staffAccess.IsFailure)
        {
            return staffAccess.Error;
        }

        if (command.Request.ApprovedMinutes < 0)
        {
            return Error.Validation(
                "InvalidMinutes",
                "Approved overtime minutes cannot be negative."
            );
        }

        if (command.Request.ApprovedMinutes > record.RecordedOvertimeMinutes)
        {
            return Error.Validation(
                "ExceedsRecorded",
                $"Approved overtime ({command.Request.ApprovedMinutes}m) cannot exceed recorded overtime ({record.RecordedOvertimeMinutes}m)."
            );
        }

        record.ApprovedOvertimeMinutes = command.Request.ApprovedMinutes;
        record.IsOvertimeApproved = true;
        record.OvertimeApprovedByUserId = _currentUser.Id;
        record.OvertimeApprovedAt = DateTimeOffset.UtcNow;
        record.OvertimeApprovalNotes = command.Request.Notes?.Trim();
        if (command.Request.OvertimeCategory.HasValue && command.Request.OvertimeCategory.Value != EgyptianOvertimeCategory.None)
        {
            record.OvertimeCategory = command.Request.OvertimeCategory.Value;
            record.OvertimeMultiplier = EgyptianOvertimeCalculator.ResolveMultiplier(
                command.Request.OvertimeCategory.Value
            );
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
