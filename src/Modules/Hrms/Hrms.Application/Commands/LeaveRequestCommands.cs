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

internal static class LeaveRequestResponseExtensions
{
    public static LeaveRequestResponse Enrich(
        this LeaveRequest leaveRequest,
        StaffMember? staff,
        LeaveType? leaveType,
        SecureIdMapper ids
    )
    {
        var dto = leaveRequest.ToResponse(ids);
        return dto with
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
        };
    }
}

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
    private readonly ICurrentUser? _currentUser;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;
    private readonly IStaffReader? _staffReader;

    public SubmitLeaveRequestCommandHandler(
        ILeaveRequestRepository requestRepository,
        IStaffMemberRepository staffRepository,
        ILeaveTypeRepository leaveTypeRepository,
        IHrmsUnitOfWork uow,
        IIdEncryptionService idEncryption,
        SecureIdMapper ids,
        IScheduleAwareLeaveCalculator? scheduleCalculator = null,
        ICurrentUser? currentUser = null,
        IOperationalScopeAccessResolver? scopeResolver = null,
        IStaffReader? staffReader = null
    )
    {
        _requestRepository = requestRepository;
        _staffRepository = staffRepository;
        _leaveTypeRepository = leaveTypeRepository;
        _uow = uow;
        _idEncryption = idEncryption;
        _ids = ids;
        _scheduleCalculator = scheduleCalculator;
        _currentUser = currentUser;
        _scopeResolver = scopeResolver;
        _staffReader = staffReader;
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

        var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
            staff,
            _scopeResolver,
            _currentUser,
            ct,
            "Operational branch scope denies submitting leave requests for this staff member.",
            allowSelfService: true,
            staffReader: _staffReader
        );
        if (accessError is not null)
        {
            return accessError;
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

        return Result.Success(leaveRequest.Enrich(staff, leaveType, _ids));
    }
}
