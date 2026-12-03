using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed record SubmitLeaveRequestCommand(CreateLeaveRequestRequest Request)
    : ICommand<LeaveRequestResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class SubmitLeaveRequestCommandHandler
    : IRequestHandler<SubmitLeaveRequestCommand, Result<LeaveRequestResponse>>
{
    private readonly ILeaveRequestRepository _requestRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly ILeaveTypeRepository _leaveTypeRepository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly IScheduleAwareLeaveCalculator? _scheduleCalculator;

    public SubmitLeaveRequestCommandHandler(
        ILeaveRequestRepository requestRepository,
        IStaffMemberRepository staffRepository,
        ILeaveTypeRepository leaveTypeRepository,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        IScheduleAwareLeaveCalculator? scheduleCalculator = null
    )
    {
        _requestRepository = requestRepository;
        _staffRepository = staffRepository;
        _leaveTypeRepository = leaveTypeRepository;
        _uow = uow;
        _idEncryption = idEncryption;
        _ids = ids;
        _scheduleCalculator = scheduleCalculator;
    }

    public async Task<Result<LeaveRequestResponse>> Handle(
        SubmitLeaveRequestCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;

        var staffId = _idEncryption.TryDecrypt(req.StaffMemberId);
        if (!staffId.HasValue)
        {
            return Error.Validation("InvalidStaffId", "Invalid staff member ID.");
        }

        var leaveTypeId = _idEncryption.TryDecrypt(req.LeaveTypeId);
        if (!leaveTypeId.HasValue)
        {
            return Error.Validation("InvalidLeaveTypeId", "Invalid leave type ID.");
        }

        if (req.StartDate > req.EndDate)
        {
            return Error.Validation("InvalidDates", "Start date cannot be after end date.");
        }

        var staff = await _staffRepository.GetByIdAsync(staffId.Value, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member not found.");
        }

        if (!staff.IsActive)
        {
            return Error.Validation(
                "InactiveStaff",
                "Cannot submit leave request for an inactive employee."
            );
        }

        var leaveType = await _leaveTypeRepository.GetByIdAsync(leaveTypeId.Value, ct);
        if (leaveType is null)
        {
            return Error.NotFound("LeaveTypeNotFound", "Selected leave type was not found.");
        }

        if (!leaveType.IsActive)
        {
            return Error.Validation("InactiveLeaveType", "Selected leave type is not active.");
        }

        // Mandatory attachment enforcement
        if (
            leaveType.RequiresAttachment
            && string.IsNullOrWhiteSpace(req.AttachmentMediaId)
            && string.IsNullOrWhiteSpace(req.AttachmentFileName)
        )
        {
            return Error.Validation(
                "AttachmentRequired",
                $"Supporting attachment is mandatory for '{leaveType.NameEn}'."
            );
        }

        // Overlapping request check
        var hasOverlap = await _requestRepository.HasOverlappingRequestAsync(
            staff.TenantId ?? Guid.Empty,
            staff.Id,
            req.StartDate,
            req.EndDate,
            null,
            ct
        );

        if (hasOverlap)
        {
            return Error.Conflict(
                "OverlappingLeave",
                "The requested leave period overlaps with an existing pending or approved leave request."
            );
        }

        // Baseline duration in days (schedule-aware)
        decimal duration;
        if (req.TotalDays.HasValue && req.TotalDays.Value > 0)
        {
            duration = req.TotalDays.Value;
        }
        else if (_scheduleCalculator != null)
        {
            var calc = await _scheduleCalculator.CalculateChargeableDaysAsync(
                staff.Id,
                req.StartDate,
                req.EndDate,
                staff.HomeBranchId,
                ct
            );
            if (calc.HasScheduleAssigned && calc.TotalChargeableDays == 0)
            {
                return Error.Validation(
                    "ZeroChargeableWorkingDays",
                    "The selected date range contains 0 chargeable working days (all selected dates are weekly rest days or official public holidays)."
                );
            }
            duration =
                calc.HasScheduleAssigned && calc.TotalChargeableDays > 0
                    ? calc.TotalChargeableDays
                    : (decimal)(req.EndDate.DayNumber - req.StartDate.DayNumber + 1);
        }
        else
        {
            duration = (decimal)(req.EndDate.DayNumber - req.StartDate.DayNumber + 1);
        }

        if (leaveType.MaxConsecutiveDays.HasValue && duration > leaveType.MaxConsecutiveDays.Value)
        {
            return Error.Validation(
                "MaxConsecutiveDaysExceeded",
                $"Leave duration ({duration} days) exceeds the maximum allowed consecutive days ({leaveType.MaxConsecutiveDays.Value} days) for '{leaveType.NameEn}'."
            );
        }

        var leaveRequest = new LeaveRequest
        {
            Id = Guid.NewGuid(),
            TenantId = staff.TenantId,
            StaffMemberId = staff.Id,
            LeaveTypeId = leaveType.Id,
            StartDate = req.StartDate,
            EndDate = req.EndDate,
            TotalDays = duration,
            Status = LeaveRequestStatus.Pending,
            Reason = req.Reason?.Trim() ?? string.Empty,
            AttachmentMediaId = req.AttachmentMediaId?.Trim(),
            AttachmentFileName = req.AttachmentFileName?.Trim(),
        };

        await _requestRepository.AddAsync(leaveRequest, ct);
        await _uow.SaveChangesAsync(ct);

        var dto = leaveRequest.ToResponse(_ids);
        return Result.Success(
            dto with
            {
                EmployeeCode = staff.EmployeeCode,
                StaffFullName = $"{staff.FirstName} {staff.LastName}".Trim(),
                DepartmentName = staff.JobTitle,
                LeaveTypeCode = leaveType.Code,
                LeaveTypeNameEn = leaveType.NameEn,
                LeaveTypeNameAr = leaveType.NameAr,
                Category = leaveType.Category,
                DeductsFromAnnualBalance = leaveType.DeductsFromAnnualBalance,
            }
        );
    }
}

public sealed record ApproveLeaveRequestCommand(
    string RequestId,
    ApproveLeaveRequestRequest Request
) : ICommand<LeaveRequestResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class ApproveLeaveRequestCommandHandler
    : IRequestHandler<ApproveLeaveRequestCommand, Result<LeaveRequestResponse>>
{
    private readonly ILeaveRequestRepository _requestRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly ILeaveTypeRepository _leaveTypeRepository;
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly ILeaveBalanceMovementRepository _movementRepository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly IAttendanceRecordRepository? _attendanceRepository;
    private readonly IScheduleAwareLeaveCalculator? _scheduleCalculator;
    private readonly INotificationService? _notificationService;

    public ApproveLeaveRequestCommandHandler(
        ILeaveRequestRepository requestRepository,
        IStaffMemberRepository staffRepository,
        ILeaveTypeRepository leaveTypeRepository,
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IHrmsUnitOfWork uow,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        IAttendanceRecordRepository? attendanceRepository = null,
        IScheduleAwareLeaveCalculator? scheduleCalculator = null,
        INotificationService? notificationService = null
    )
    {
        _requestRepository = requestRepository;
        _staffRepository = staffRepository;
        _leaveTypeRepository = leaveTypeRepository;
        _balanceRepository = balanceRepository;
        _movementRepository = movementRepository;
        _uow = uow;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _ids = ids;
        _attendanceRepository = attendanceRepository;
        _scheduleCalculator = scheduleCalculator;
        _notificationService = notificationService;
    }

    public async Task<Result<LeaveRequestResponse>> Handle(
        ApproveLeaveRequestCommand command,
        CancellationToken ct
    )
    {
        var requestId = _idEncryption.TryDecrypt(command.RequestId);
        if (!requestId.HasValue)
        {
            return Error.Validation("InvalidRequestId", "Invalid leave request ID.");
        }

        var leaveRequest = await _requestRepository.GetByIdAsync(requestId.Value, ct);
        if (leaveRequest is null)
        {
            return Error.NotFound("LeaveRequestNotFound", "Leave request was not found.");
        }

        if (!leaveRequest.CanApprove)
        {
            return Error.Validation(
                "InvalidStatus",
                $"Cannot approve leave request in '{leaveRequest.Status}' status."
            );
        }

        var staff = await _staffRepository.GetByIdAsync(leaveRequest.StaffMemberId, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member was not found.");
        }

        var leaveType = await _leaveTypeRepository.GetByIdAsync(leaveRequest.LeaveTypeId, ct);
        if (leaveType is null)
        {
            return Error.NotFound("LeaveTypeNotFound", "Leave type was not found.");
        }

        // Schedule-aware working day verification before debit
        if (_scheduleCalculator != null)
        {
            var calc = await _scheduleCalculator.CalculateChargeableDaysAsync(
                leaveRequest.StaffMemberId,
                leaveRequest.StartDate,
                leaveRequest.EndDate,
                staff.HomeBranchId,
                ct
            );

            if (calc.ReviewRequired)
            {
                // The leave request requires schedule review (e.g. employee has no active schedule assignment).
                // It cannot silently consume estimated calendar days as a confirmed calculation.
                if (
                    !command.Request.ConfirmedTotalDays.HasValue
                    || command.Request.ConfirmedTotalDays.Value <= 0
                )
                {
                    return Error.Validation(
                        "ScheduleReviewRequired",
                        $"Cannot approve leave request: {calc.ReviewReason ?? "Schedule review required."} An authorized operator must explicitly provide ConfirmedTotalDays before approval."
                    );
                }

                leaveRequest.TotalDays = command.Request.ConfirmedTotalDays.Value;
            }
            else if (calc.HasScheduleAssigned && calc.TotalChargeableDays > 0)
            {
                if (
                    command.Request.ConfirmedTotalDays.HasValue
                    && command.Request.ConfirmedTotalDays.Value > 0
                )
                {
                    leaveRequest.TotalDays = command.Request.ConfirmedTotalDays.Value;
                }
                else
                {
                    leaveRequest.TotalDays = calc.TotalChargeableDays;
                }
            }
        }

        // Atomic balance check and debit if leave type deducts from annual balance
        if (leaveType.DeductsFromAnnualBalance)
        {
            var year = leaveRequest.StartDate.Year;
            var balance = await _balanceRepository.GetByStaffAndYearAsync(
                leaveRequest.StaffMemberId,
                year,
                ct
            );

            if (balance is null)
            {
                balance = new LeaveBalance
                {
                    Id = Guid.NewGuid(),
                    TenantId = leaveRequest.TenantId,
                    StaffMemberId = leaveRequest.StaffMemberId,
                    LeaveYear = year,
                };
                await _balanceRepository.AddAsync(balance, ct);
            }

            // Idempotency check: prevent double-debiting on repeated approval
            var approvalIdempotencyKey = $"leave-approval-{leaveRequest.Id}";
            var existingDebit = await _movementRepository.GetByIdempotencyKeyAsync(
                approvalIdempotencyKey,
                ct
            );

            if (existingDebit is null)
            {
                if (balance.RemainingDays < leaveRequest.TotalDays)
                {
                    return Error.Validation(
                        "InsufficientLeaveBalance",
                        $"Employee does not have sufficient leave balance. Remaining: {balance.RemainingDays} days, Requested: {leaveRequest.TotalDays} days."
                    );
                }

                balance.DebitUsedDays(leaveRequest.TotalDays);
                _balanceRepository.Update(balance);

                var movement = new LeaveBalanceMovement
                {
                    Id = Guid.NewGuid(),
                    TenantId = leaveRequest.TenantId,
                    LeaveBalanceId = balance.Id,
                    StaffMemberId = leaveRequest.StaffMemberId,
                    MovementType = LeaveBalanceMovementType.LeaveDebit,
                    AmountDays = -leaveRequest.TotalDays,
                    BalanceAfter = balance.RemainingDays,
                    Reason =
                        $"Approved leave request ({leaveRequest.StartDate:yyyy-MM-dd} to {leaveRequest.EndDate:yyyy-MM-dd})",
                    ReferenceId = leaveRequest.Id,
                    IdempotencyKey = approvalIdempotencyKey,
                };

                await _movementRepository.AddAsync(movement, ct);
            }
        }

        // Attendance Reconciliation (Phase 04 Sprint 03)
        if (_attendanceRepository != null)
        {
            var existingAttendance = await _attendanceRepository.GetByDateRangeAsync(
                leaveRequest.StartDate,
                leaveRequest.EndDate,
                staff.HomeBranchId,
                leaveRequest.StaffMemberId,
                ct
            );

            // Confirmed absence conflict check: approved leave does not silently overwrite confirmed absence
            var confirmedAbsence = existingAttendance.FirstOrDefault(a => a.IsConfirmedAbsence);
            if (confirmedAbsence != null)
            {
                return Error.Conflict(
                    "ConfirmedAbsenceConflict",
                    $"Cannot approve leave request: a confirmed absence is recorded on {confirmedAbsence.Date:yyyy-MM-dd}. An authorized operator must reconcile the confirmed absence before leave approval."
                );
            }

            for (var d = leaveRequest.StartDate; d <= leaveRequest.EndDate; d = d.AddDays(1))
            {
                var record = existingAttendance.FirstOrDefault(a => a.Date == d);
                if (record != null)
                {
                    record.LeaveRequestId = leaveRequest.Id;
                    record.IsConfirmedAbsence = false; // An approved leave does not generate or retain a false confirmed absence
                    record.ConfirmedAbsenceReason = null;
                    record.ConfirmedAbsenceByUserId = null;
                    record.ConfirmedAbsenceAt = null;

                    if (record.CheckInTime.HasValue || record.CheckOutTime.HasValue)
                    {
                        // Raw punches exist: preserve raw punches without destroying them, append reconciliation note
                        record.Notes = string.IsNullOrWhiteSpace(record.Notes)
                            ? $"Approved Leave ({leaveType.Code}). Raw punches preserved."
                            : $"{record.Notes}; Approved Leave ({leaveType.Code}). Raw punches preserved.";
                        _attendanceRepository.Update(record);
                    }
                    else
                    {
                        record.Status = AttendanceStatus.OnLeave;
                        record.Notes = $"Approved Leave ({leaveType.Code} - {leaveType.NameEn})";
                        _attendanceRepository.Update(record);
                    }
                }
                else
                {
                    var newRecord = new AttendanceRecord
                    {
                        Id = Guid.NewGuid(),
                        TenantId = leaveRequest.TenantId,
                        StaffMemberId = leaveRequest.StaffMemberId,
                        Date = d,
                        Status = AttendanceStatus.OnLeave,
                        LeaveRequestId = leaveRequest.Id,
                        Source = AttendanceSource.Manual,
                        Timezone = "UTC",
                        Notes = $"Approved Leave ({leaveType.Code} - {leaveType.NameEn})",
                        IsConfirmedAbsence = false,
                    };
                    await _attendanceRepository.AddAsync(newRecord, ct);
                }
            }
        }

        var approverId = _currentUser.Id?.ToString() ?? "system";
        leaveRequest.Approve(approverId, command.Request.DecisionReason);

        _requestRepository.Update(leaveRequest);
        await _uow.SaveChangesAsync(ct);

        if (
            _notificationService is not null
            && staff.IdentityUserId is Guid targetUserId
            && targetUserId != Guid.Empty
        )
        {
            await _notificationService.SendAsync(
                title: "Leave Request Approved",
                body: $"Your {leaveType.NameEn} request ({leaveRequest.StartDate:yyyy-MM-dd} to {leaveRequest.EndDate:yyyy-MM-dd}) has been approved.",
                type: Core.Domain.Enums.NotificationType.Success,
                target: Core.Domain.Enums.NotificationTarget.User,
                userId: targetUserId,
                tenantId: leaveRequest.TenantId,
                category: Core.Domain.Enums.NotificationCategory.Activity,
                actionUrl: "/hrms/leaves",
                ct: ct,
                idempotencyKey: $"hrms:leave-request:{leaveRequest.Id}:approved",
                titleEn: "Leave Request Approved",
                titleAr: "تمت الموافقة على طلب الإجازة",
                bodyEn: $"Your {leaveType.NameEn} request ({leaveRequest.StartDate:yyyy-MM-dd} to {leaveRequest.EndDate:yyyy-MM-dd}) has been approved.",
                bodyAr: $"تمت الموافقة على طلب إجازة {leaveType.NameAr} ({leaveRequest.StartDate:yyyy-MM-dd} إلى {leaveRequest.EndDate:yyyy-MM-dd})."
            );
        }

        var dto = leaveRequest.ToResponse(_ids);
        return Result.Success(
            dto with
            {
                EmployeeCode = staff.EmployeeCode,
                StaffFullName = $"{staff.FirstName} {staff.LastName}".Trim(),
                DepartmentName = staff.JobTitle,
                LeaveTypeCode = leaveType.Code,
                LeaveTypeNameEn = leaveType.NameEn,
                LeaveTypeNameAr = leaveType.NameAr,
                Category = leaveType.Category,
                DeductsFromAnnualBalance = leaveType.DeductsFromAnnualBalance,
            }
        );
    }
}

public sealed record RejectLeaveRequestCommand(string RequestId, RejectLeaveRequestRequest Request)
    : ICommand<LeaveRequestResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class RejectLeaveRequestCommandHandler
    : IRequestHandler<RejectLeaveRequestCommand, Result<LeaveRequestResponse>>
{
    private readonly ILeaveRequestRepository _requestRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly ILeaveTypeRepository _leaveTypeRepository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly INotificationService? _notificationService;

    public RejectLeaveRequestCommandHandler(
        ILeaveRequestRepository requestRepository,
        IStaffMemberRepository staffRepository,
        ILeaveTypeRepository leaveTypeRepository,
        IHrmsUnitOfWork uow,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        INotificationService? notificationService = null
    )
    {
        _requestRepository = requestRepository;
        _staffRepository = staffRepository;
        _leaveTypeRepository = leaveTypeRepository;
        _uow = uow;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _ids = ids;
        _notificationService = notificationService;
    }

    public async Task<Result<LeaveRequestResponse>> Handle(
        RejectLeaveRequestCommand command,
        CancellationToken ct
    )
    {
        var requestId = _idEncryption.TryDecrypt(command.RequestId);
        if (!requestId.HasValue)
        {
            return Error.Validation("InvalidRequestId", "Invalid leave request ID.");
        }

        var leaveRequest = await _requestRepository.GetByIdAsync(requestId.Value, ct);
        if (leaveRequest is null)
        {
            return Error.NotFound("LeaveRequestNotFound", "Leave request was not found.");
        }

        if (!leaveRequest.CanReject)
        {
            return Error.Validation(
                "InvalidStatus",
                $"Cannot reject leave request in '{leaveRequest.Status}' status."
            );
        }

        if (string.IsNullOrWhiteSpace(command.Request.Reason))
        {
            return Error.Validation(
                "ReasonRequired",
                "A reason is mandatory when rejecting a leave request."
            );
        }

        var staff = await _staffRepository.GetByIdAsync(leaveRequest.StaffMemberId, ct);
        var leaveType = await _leaveTypeRepository.GetByIdAsync(leaveRequest.LeaveTypeId, ct);

        var rejecterId = _currentUser.Id?.ToString() ?? "system";
        leaveRequest.Reject(rejecterId, command.Request.Reason.Trim());

        _requestRepository.Update(leaveRequest);
        await _uow.SaveChangesAsync(ct);

        if (
            _notificationService is not null
            && staff?.IdentityUserId is Guid targetUserId
            && targetUserId != Guid.Empty
        )
        {
            var typeNameEn = leaveType?.NameEn ?? "Leave";
            var typeNameAr = leaveType?.NameAr ?? "الإجازة";
            await _notificationService.SendAsync(
                title: "Leave Request Rejected",
                body: $"Your {typeNameEn} request ({leaveRequest.StartDate:yyyy-MM-dd} to {leaveRequest.EndDate:yyyy-MM-dd}) was rejected: {leaveRequest.DecisionReason}",
                type: Core.Domain.Enums.NotificationType.Warning,
                target: Core.Domain.Enums.NotificationTarget.User,
                userId: targetUserId,
                tenantId: leaveRequest.TenantId,
                category: Core.Domain.Enums.NotificationCategory.Activity,
                actionUrl: "/hrms/leaves",
                ct: ct,
                idempotencyKey: $"hrms:leave-request:{leaveRequest.Id}:rejected",
                titleEn: "Leave Request Rejected",
                titleAr: "تم رفض طلب الإجازة",
                bodyEn: $"Your {typeNameEn} request ({leaveRequest.StartDate:yyyy-MM-dd} to {leaveRequest.EndDate:yyyy-MM-dd}) was rejected: {leaveRequest.DecisionReason}",
                bodyAr: $"تم رفض طلب إجازة {typeNameAr} ({leaveRequest.StartDate:yyyy-MM-dd} إلى {leaveRequest.EndDate:yyyy-MM-dd}): {leaveRequest.DecisionReason}"
            );
        }

        var dto = leaveRequest.ToResponse(_ids);
        return Result.Success(
            dto with
            {
                EmployeeCode = staff?.EmployeeCode ?? string.Empty,
                StaffFullName = staff is not null
                    ? $"{staff.FirstName} {staff.LastName}".Trim()
                    : string.Empty,
                DepartmentName = staff?.JobTitle,
                LeaveTypeCode = leaveType?.Code ?? string.Empty,
                LeaveTypeNameEn = leaveType?.NameEn ?? string.Empty,
                LeaveTypeNameAr = leaveType?.NameAr ?? string.Empty,
                Category = leaveType?.Category ?? LeaveCategory.Annual,
                DeductsFromAnnualBalance = leaveType?.DeductsFromAnnualBalance ?? true,
            }
        );
    }
}

public sealed record CancelLeaveRequestCommand(string RequestId, CancelLeaveRequestRequest Request)
    : ICommand<LeaveRequestResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class CancelLeaveRequestCommandHandler
    : IRequestHandler<CancelLeaveRequestCommand, Result<LeaveRequestResponse>>
{
    private readonly ILeaveRequestRepository _requestRepository;
    private readonly IStaffMemberRepository _staffRepository;
    private readonly ILeaveTypeRepository _leaveTypeRepository;
    private readonly ILeaveBalanceRepository _balanceRepository;
    private readonly ILeaveBalanceMovementRepository _movementRepository;
    private readonly IHrmsUnitOfWork _uow;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _ids;
    private readonly IAttendanceRecordRepository? _attendanceRepository;

    public CancelLeaveRequestCommandHandler(
        ILeaveRequestRepository requestRepository,
        IStaffMemberRepository staffRepository,
        ILeaveTypeRepository leaveTypeRepository,
        ILeaveBalanceRepository balanceRepository,
        ILeaveBalanceMovementRepository movementRepository,
        IHrmsUnitOfWork uow,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        IAttendanceRecordRepository? attendanceRepository = null
    )
    {
        _requestRepository = requestRepository;
        _staffRepository = staffRepository;
        _leaveTypeRepository = leaveTypeRepository;
        _balanceRepository = balanceRepository;
        _movementRepository = movementRepository;
        _uow = uow;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _ids = ids;
        _attendanceRepository = attendanceRepository;
    }

    public async Task<Result<LeaveRequestResponse>> Handle(
        CancelLeaveRequestCommand command,
        CancellationToken ct
    )
    {
        var requestId = _idEncryption.TryDecrypt(command.RequestId);
        if (!requestId.HasValue)
        {
            return Error.Validation("InvalidRequestId", "Invalid leave request ID.");
        }

        var leaveRequest = await _requestRepository.GetByIdAsync(requestId.Value, ct);
        if (leaveRequest is null)
        {
            return Error.NotFound("LeaveRequestNotFound", "Leave request was not found.");
        }

        if (!leaveRequest.CanCancel)
        {
            return Error.Validation(
                "InvalidStatus",
                $"Cannot cancel leave request in '{leaveRequest.Status}' status."
            );
        }

        if (string.IsNullOrWhiteSpace(command.Request.Reason))
        {
            return Error.Validation(
                "ReasonRequired",
                "A reason is mandatory when cancelling a leave request."
            );
        }

        var staff = await _staffRepository.GetByIdAsync(leaveRequest.StaffMemberId, ct);
        var leaveType = await _leaveTypeRepository.GetByIdAsync(leaveRequest.LeaveTypeId, ct);

        // Revert balance debit if the request had previously been approved and deducted from annual balance
        if (
            leaveRequest.Status == LeaveRequestStatus.Approved
            && leaveType is not null
            && leaveType.DeductsFromAnnualBalance
        )
        {
            var year = leaveRequest.StartDate.Year;
            var balance = await _balanceRepository.GetByStaffAndYearAsync(
                leaveRequest.StaffMemberId,
                year,
                ct
            );

            if (balance is not null)
            {
                var reversalIdempotencyKey = $"leave-cancel-{leaveRequest.Id}";
                var existingReversal = await _movementRepository.GetByIdempotencyKeyAsync(
                    reversalIdempotencyKey,
                    ct
                );

                if (existingReversal is null)
                {
                    balance.RevertUsedDays(leaveRequest.TotalDays);
                    _balanceRepository.Update(balance);

                    var movement = new LeaveBalanceMovement
                    {
                        Id = Guid.NewGuid(),
                        TenantId = leaveRequest.TenantId,
                        LeaveBalanceId = balance.Id,
                        StaffMemberId = leaveRequest.StaffMemberId,
                        MovementType = LeaveBalanceMovementType.LeaveReversal,
                        AmountDays = leaveRequest.TotalDays,
                        BalanceAfter = balance.RemainingDays,
                        Reason =
                            $"Reversal of cancelled leave request: {command.Request.Reason.Trim()}",
                        ReferenceId = leaveRequest.Id,
                        IdempotencyKey = reversalIdempotencyKey,
                    };

                    await _movementRepository.AddAsync(movement, ct);
                }
            }
        }

        // Revert attendance overlay if any attendance record was linked to this leave request
        if (_attendanceRepository != null)
        {
            var linkedAttendance = await _attendanceRepository.GetByDateRangeAsync(
                leaveRequest.StartDate,
                leaveRequest.EndDate,
                staff?.HomeBranchId,
                leaveRequest.StaffMemberId,
                ct
            );

            foreach (var rec in linkedAttendance.Where(a => a.LeaveRequestId == leaveRequest.Id))
            {
                rec.LeaveRequestId = null;
                // Cancelling approved leave does not automatically classify a missing punch as confirmed absence
                rec.IsConfirmedAbsence = false;
                rec.ConfirmedAbsenceReason = null;
                rec.ConfirmedAbsenceByUserId = null;
                rec.ConfirmedAbsenceAt = null;

                if (!rec.CheckInTime.HasValue && !rec.CheckOutTime.HasValue)
                {
                    // No raw punches: safe to reset OnLeave status to Incomplete (not confirmed absence)
                    rec.Status = AttendanceStatus.Incomplete;
                    rec.Notes = string.IsNullOrWhiteSpace(rec.Notes)
                        ? $"Leave cancelled: {command.Request.Reason.Trim()}"
                        : $"{rec.Notes}; Leave cancelled: {command.Request.Reason.Trim()}";
                    _attendanceRepository.Update(rec);
                }
                else
                {
                    // Preserve raw punches! Restore Present or Incomplete status based on punches
                    rec.Status =
                        (rec.CheckInTime.HasValue && rec.CheckOutTime.HasValue)
                            ? AttendanceStatus.Present
                            : AttendanceStatus.Incomplete;
                    rec.Notes = string.IsNullOrWhiteSpace(rec.Notes)
                        ? "Leave cancelled. Raw punches preserved."
                        : $"{rec.Notes}; Leave cancelled. Raw punches preserved.";
                    _attendanceRepository.Update(rec);
                }
            }
        }

        var cancellerId = _currentUser.Id?.ToString() ?? "system";
        leaveRequest.Cancel(cancellerId, command.Request.Reason.Trim());

        _requestRepository.Update(leaveRequest);
        await _uow.SaveChangesAsync(ct);

        var dto = leaveRequest.ToResponse(_ids);
        return Result.Success(
            dto with
            {
                EmployeeCode = staff?.EmployeeCode ?? string.Empty,
                StaffFullName = staff is not null
                    ? $"{staff.FirstName} {staff.LastName}".Trim()
                    : string.Empty,
                DepartmentName = staff?.JobTitle,
                LeaveTypeCode = leaveType?.Code ?? string.Empty,
                LeaveTypeNameEn = leaveType?.NameEn ?? string.Empty,
                LeaveTypeNameAr = leaveType?.NameAr ?? string.Empty,
                Category = leaveType?.Category ?? LeaveCategory.Annual,
                DeductsFromAnnualBalance = leaveType?.DeductsFromAnnualBalance ?? true,
            }
        );
    }
}
