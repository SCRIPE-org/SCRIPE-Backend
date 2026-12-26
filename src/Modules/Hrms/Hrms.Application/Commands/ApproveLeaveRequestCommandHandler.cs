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
using Microsoft.Extensions.Logging;

namespace Hrms.Application.Commands;

public sealed record ApproveLeaveRequestCommand(
    string RequestId,
    ApproveLeaveRequestRequest Request
) : ICommand<LeaveRequestResponse>, IRequireFeature, IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Approves a pending leave request after enforcing tenant ownership and fail-closed operational branch scope.
/// </summary>
public sealed partial class ApproveLeaveRequestCommandHandler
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
    private readonly IStaffReader? _staffReader;
    private readonly ILogger<ApproveLeaveRequestCommandHandler>? _logger;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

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
        INotificationService? notificationService = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IStaffReader? staffReader = null,
        ILogger<ApproveLeaveRequestCommandHandler>? logger = null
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
        _staffReader = staffReader;
        _logger = logger;
        _scopeResolver = scopeResolver;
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

        var tenantError = HrmsBranchScopeHelper.VerifyTenantOwnership(
            _currentUser,
            leaveRequest.TenantId
        );
        if (tenantError is not null)
        {
            return tenantError;
        }

        var staff = await _staffRepository.GetByIdAsync(leaveRequest.StaffMemberId, ct);
        if (staff is null)
        {
            return Error.NotFound("StaffNotFound", "Staff member was not found.");
        }

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies approving leave requests for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        if (!leaveRequest.CanApprove)
        {
            return Error.Validation(
                "InvalidStatus",
                $"Cannot approve leave request in '{leaveRequest.Status}' status."
            );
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
                leaveRequest.TotalDays =
                    command.Request.ConfirmedTotalDays is { } confirmed && confirmed > 0
                        ? confirmed
                        : calc.TotalChargeableDays;
            }
        }

        // Atomic balance check and debit if leave type deducts from annual balance
        if (leaveType.DeductsFromAnnualBalance)
        {
            var debitError = await DebitAnnualLeaveBalanceAsync(leaveRequest, ct);
            if (debitError is not null)
            {
                return debitError;
            }
        }

        // Attendance Reconciliation (Phase 04 Sprint 03)
        if (_attendanceRepository != null)
        {
            var reconError = await ReconcileApprovedAttendanceAsync(
                leaveRequest,
                staff,
                leaveType,
                ct
            );
            if (reconError is not null)
            {
                return reconError;
            }
        }

        var approverId = _currentUser.Id?.ToString() ?? "system";
        leaveRequest.Approve(approverId, command.Request.DecisionReason);

        _requestRepository.Update(leaveRequest);
        await _uow.SaveChangesAsync(ct);

        if (
            _notificationService is null
            || _staffReader is null
            || leaveRequest.TenantId is not Guid recipientTenant
            || recipientTenant == Guid.Empty
        )
        {
            return Result.Success(leaveRequest.Enrich(staff, leaveType, _ids));
        }

        var recipientUserId = await LeaveDecisionNotificationRecipient.ResolveAsync(
            _staffReader,
            recipientTenant,
            leaveRequest.StaffMemberId,
            _logger,
            ct
        );
        if (recipientUserId is Guid targetUserId)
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

        return Result.Success(leaveRequest.Enrich(staff, leaveType, _ids));
    }

    private async Task<Error?> DebitAnnualLeaveBalanceAsync(
        LeaveRequest leaveRequest,
        CancellationToken ct
    )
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

        return null;
    }
}
