using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed record CancelLeaveRequestCommand(string RequestId, CancelLeaveRequestRequest Request)
    : ICommand<LeaveRequestResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Cancels a leave request (with self-service ownership or fail-closed branch access) and reverts
/// balance and attendance reconciliation atomically.
/// </summary>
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
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IStaffReader? _staffReader;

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
        IAttendanceRecordRepository? attendanceRepository = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IStaffReader? staffReader = null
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
        _scopeResolver = scopeResolver;
        _staffReader = staffReader;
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

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            leaveRequest.TenantId
        );
        if (tenantError is not null)
        {
            return tenantError;
        }

        var staff = await _staffRepository.GetByIdAsync(leaveRequest.StaffMemberId, ct);
        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies cancelling leave requests for this staff member.",
            allowSelfService: true,
            staffReader: _staffReader
        );
        if (accessError is not null)
        {
            return accessError;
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

        var leaveType = await _leaveTypeRepository.GetByIdAsync(leaveRequest.LeaveTypeId, ct);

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
                rec.IsConfirmedAbsence = false;
                rec.ConfirmedAbsenceReason = null;
                rec.ConfirmedAbsenceByUserId = null;
                rec.ConfirmedAbsenceAt = null;

                if (!rec.CheckInTime.HasValue && !rec.CheckOutTime.HasValue)
                {
                    rec.Status = AttendanceStatus.Incomplete;
                    rec.Notes = string.IsNullOrWhiteSpace(rec.Notes)
                        ? $"Leave cancelled: {command.Request.Reason.Trim()}"
                        : $"{rec.Notes}; Leave cancelled: {command.Request.Reason.Trim()}";
                    _attendanceRepository.Update(rec);
                }
                else
                {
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

        return Result.Success(leaveRequest.Enrich(staff, leaveType, _ids));
    }
}
