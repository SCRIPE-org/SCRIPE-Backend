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
/// Creates or overwrites a manual attendance punch after verifying tenant and staff branch scope.
/// </summary>
public sealed class CreateManualAttendancePunchCommandHandler
    : IRequestHandler<CreateManualAttendancePunchCommand, Result<string>>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IStaffScheduleAssignmentRepository _scheduleAssignmentRepo;
    private readonly IShiftTemplateRepository _shiftTemplateRepo;
    private readonly IWorkScheduleRepository _workScheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateManualAttendancePunchCommandHandler(
        IAttendanceRecordRepository attendanceRepo,
        IStaffMemberRepository staffRepo,
        IStaffScheduleAssignmentRepository scheduleAssignmentRepo,
        IShiftTemplateRepository shiftTemplateRepo,
        IWorkScheduleRepository workScheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _attendanceRepo = attendanceRepo;
        _staffRepo = staffRepo;
        _scheduleAssignmentRepo = scheduleAssignmentRepo;
        _shiftTemplateRepo = shiftTemplateRepo;
        _workScheduleRepo = workScheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<string>> Handle(
        CreateManualAttendancePunchCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);

        var staffMemberId = _idEncryption.TryDecrypt(req.StaffMemberId);
        if (!staffMemberId.HasValue || staffMemberId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid staff member identifier.");
        }

        Guid? shiftTemplateId = null;
        if (!string.IsNullOrWhiteSpace(req.ShiftTemplateId))
        {
            shiftTemplateId = _idEncryption.TryDecrypt(req.ShiftTemplateId);
            if (!shiftTemplateId.HasValue || shiftTemplateId.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidId, "Invalid shift template identifier.");
            }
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
            "Operational branch scope denies recording manual attendance punches for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        if (req.CheckInTime.HasValue && req.CheckOutTime.HasValue)
        {
            var diff = req.CheckOutTime.Value - req.CheckInTime.Value;
            if (diff.TotalHours < 0)
            {
                return Error.Validation(
                    "InvalidTimeRange",
                    "CheckOutTime cannot be earlier than CheckInTime."
                );
            }
        }

        var primarySchedule = await _scheduleAssignmentRepo.GetPrimaryForDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );
        ShiftTemplate? shift = null;
        if (shiftTemplateId.HasValue)
        {
            shift = await _shiftTemplateRepo.GetByIdAsync(shiftTemplateId.Value, ct);
        }
        WorkSchedule? schedule = null;
        if (primarySchedule != null)
        {
            schedule = await _workScheduleRepo.GetByIdAsync(primarySchedule.WorkScheduleId, ct);
        }

        var existing = await _attendanceRepo.GetByStaffMemberAndDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );
        if (existing != null)
        {
            existing.CheckInTime = req.CheckInTime?.ToUniversalTime() ?? existing.CheckInTime;
            existing.CheckOutTime = req.CheckOutTime?.ToUniversalTime() ?? existing.CheckOutTime;
            existing.Source = AttendanceSource.Manual;
            existing.ShiftTemplateId = shiftTemplateId ?? existing.ShiftTemplateId;
            existing.WorkScheduleId = primarySchedule?.WorkScheduleId ?? existing.WorkScheduleId;
            existing.Timezone = !string.IsNullOrWhiteSpace(req.Timezone)
                ? req.Timezone
                : existing.Timezone;
            existing.Notes = req.Notes ?? existing.Notes;
            existing.IsManuallyCorrected = true;

            AttendancePolicyCalculator.ApplyPolicy(existing, shift, schedule);

            await _unitOfWork.SaveChangesAsync(ct);
            return Result<string>.Success(_idEncryption.Encrypt(existing.Id));
        }

        var record = new AttendanceRecord
        {
            TenantId = tenantId,
            StaffMemberId = staffMemberId.Value,
            Date = req.Date,
            CheckInTime = req.CheckInTime?.ToUniversalTime(),
            CheckOutTime = req.CheckOutTime?.ToUniversalTime(),
            Source = AttendanceSource.Manual,
            WorkScheduleId = primarySchedule?.WorkScheduleId,
            ShiftTemplateId = shiftTemplateId,
            Timezone = req.Timezone,
            Notes = req.Notes,
            IsManuallyCorrected = true,
        };

        AttendancePolicyCalculator.ApplyPolicy(record, shift, schedule);

        await _attendanceRepo.AddAsync(record, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(record.Id));
    }
}

/// <summary>
/// Updates an existing attendance punch record after enforcing tenant and operational branch scope.
/// </summary>
public sealed class UpdateAttendancePunchCommandHandler
    : IRequestHandler<UpdateAttendancePunchCommand, Result>
{
    private readonly IAttendanceRecordRepository _attendanceRepo;
    private readonly IShiftTemplateRepository _shiftTemplateRepo;
    private readonly IWorkScheduleRepository _workScheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IStaffMemberRepository? _staffRepo;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateAttendancePunchCommandHandler(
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

    public async Task<Result> Handle(UpdateAttendancePunchCommand command, CancellationToken ct)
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
            "Operational branch scope denies modifying this attendance record."
        );
        if (staffAccess.IsFailure)
        {
            return staffAccess.Error;
        }

        if (command.Request.CheckInTime.HasValue)
        {
            record.CheckInTime = command.Request.CheckInTime.Value.ToUniversalTime();
        }
        if (command.Request.CheckOutTime.HasValue)
        {
            record.CheckOutTime = command.Request.CheckOutTime.Value.ToUniversalTime();
        }

        if (record.CheckInTime.HasValue && record.CheckOutTime.HasValue)
        {
            var diff = record.CheckOutTime.Value - record.CheckInTime.Value;
            if (diff.TotalHours < 0)
            {
                return Error.Validation(
                    "InvalidTimeRange",
                    "CheckOutTime cannot be earlier than CheckInTime."
                );
            }
        }

        if (command.Request.Notes != null)
        {
            record.Notes = command.Request.Notes;
        }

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

        if (command.Request.Status.HasValue)
        {
            record.Status = command.Request.Status.Value;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
