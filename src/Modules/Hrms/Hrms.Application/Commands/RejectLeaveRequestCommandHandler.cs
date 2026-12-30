using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Hrms.Application.Abstractions;
using Hrms.Application.DTOs;
using Hrms.Application.Services;
using Hrms.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Hrms.Application.Commands;

public sealed record RejectLeaveRequestCommand(string RequestId, RejectLeaveRequestRequest Request)
    : ICommand<LeaveRequestResponse>,
        IRequireFeature,
        IIdempotentCommand
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

/// <summary>
/// Rejects a leave request after verifying tenant ownership and fail-closed operational branch scope.
/// </summary>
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
    private readonly IStaffReader? _staffReader;
    private readonly ILogger<RejectLeaveRequestCommandHandler>? _logger;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public RejectLeaveRequestCommandHandler(
        ILeaveRequestRepository requestRepository,
        IStaffMemberRepository staffRepository,
        ILeaveTypeRepository leaveTypeRepository,
        IHrmsUnitOfWork uow,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        INotificationService? notificationService = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IStaffReader? staffReader = null,
        ILogger<RejectLeaveRequestCommandHandler>? logger = null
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
        _staffReader = staffReader;
        _logger = logger;
        _scopeResolver = scopeResolver;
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
            "Operational branch scope denies rejecting leave requests for this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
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

        var leaveType = await _leaveTypeRepository.GetByIdAsync(leaveRequest.LeaveTypeId, ct);

        var rejecterId = _currentUser.Id?.ToString() ?? "system";
        leaveRequest.Reject(rejecterId, command.Request.Reason.Trim());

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

        return Result.Success(leaveRequest.Enrich(staff, leaveType, _ids));
    }
}
