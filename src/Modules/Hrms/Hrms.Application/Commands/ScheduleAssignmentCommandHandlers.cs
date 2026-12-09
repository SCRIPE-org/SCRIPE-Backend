using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Application.Services;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

/// <summary>
/// Creates, updates, and deletes staff schedule assignments while enforcing operational branch scope.
/// </summary>
public sealed class CreateScheduleAssignmentCommandHandler
    : IRequestHandler<CreateScheduleAssignmentCommand, Result<string>>
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IWorkScheduleRepository _scheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateScheduleAssignmentCommandHandler(
        IStaffScheduleAssignmentRepository assignmentRepo,
        IStaffMemberRepository staffRepo,
        IWorkScheduleRepository scheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _assignmentRepo = assignmentRepo;
        _staffRepo = staffRepo;
        _scheduleRepo = scheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<string>> Handle(
        CreateScheduleAssignmentCommand command,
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

        var workScheduleId = _idEncryption.TryDecrypt(req.WorkScheduleId);
        if (!workScheduleId.HasValue || workScheduleId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid work schedule identifier.");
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
            "Operational branch scope denies assigning work schedules to this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        var schedule = await _scheduleRepo.GetByIdAsync(workScheduleId.Value, ct);
        if (schedule == null || schedule.TenantId != tenantId || schedule.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "Work schedule not found or does not belong to your tenant."
            );
        }

        if (req.IsPrimary)
        {
            var existing = await _assignmentRepo.GetByStaffMemberIdAsync(staffMemberId.Value, ct);
            foreach (var a in existing.Where(a => a.IsPrimary && a.IsActive))
            {
                if (a.EffectiveEndDate == null || a.EffectiveEndDate >= req.EffectiveStartDate)
                {
                    a.EffectiveEndDate = req.EffectiveStartDate.AddDays(-1);
                    if (a.EffectiveEndDate < a.EffectiveStartDate)
                    {
                        a.IsActive = false;
                        a.IsPrimary = false;
                    }
                }
            }
        }

        var assignment = new StaffScheduleAssignment
        {
            TenantId = tenantId,
            StaffMemberId = staffMemberId.Value,
            WorkScheduleId = workScheduleId.Value,
            EffectiveStartDate = req.EffectiveStartDate,
            EffectiveEndDate = req.EffectiveEndDate,
            IsPrimary = req.IsPrimary,
            IsActive = true,
            Notes = req.Notes,
        };

        await _assignmentRepo.AddAsync(assignment, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(assignment.Id));
    }
}

public sealed class UpdateScheduleAssignmentCommandHandler
    : IRequestHandler<UpdateScheduleAssignmentCommand, Result>
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly IWorkScheduleRepository _scheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IStaffMemberRepository? _staffRepo;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateScheduleAssignmentCommandHandler(
        IStaffScheduleAssignmentRepository assignmentRepo,
        IWorkScheduleRepository scheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IStaffMemberRepository? staffRepo = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _assignmentRepo = assignmentRepo;
        _scheduleRepo = scheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _staffRepo = staffRepo;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(UpdateScheduleAssignmentCommand command, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                "Invalid schedule assignment identifier."
            );
        }

        var workScheduleId = _idEncryption.TryDecrypt(command.Request.WorkScheduleId);
        if (!workScheduleId.HasValue || workScheduleId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid work schedule identifier.");
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        var assignment = await _assignmentRepo.GetByIdAsync(id.Value, ct);
        if (assignment == null || assignment.TenantId != tenantId || assignment.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Schedule assignment not found.");
        }

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepo,
            _scopeResolver,
            _currentUser,
            assignment.StaffMemberId,
            ct,
            ErrorCodes.NotFound,
            "Operational branch scope denies modifying this schedule assignment."
        );
        if (staffAccess.IsFailure)
        {
            return staffAccess.Error;
        }

        var schedule = await _scheduleRepo.GetByIdAsync(workScheduleId.Value, ct);
        if (schedule == null || schedule.TenantId != tenantId || schedule.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found.");
        }

        assignment.WorkScheduleId = workScheduleId.Value;
        assignment.EffectiveStartDate = command.Request.EffectiveStartDate;
        assignment.EffectiveEndDate = command.Request.EffectiveEndDate;
        assignment.IsPrimary = command.Request.IsPrimary;
        assignment.IsActive = command.Request.IsActive;
        assignment.Notes = command.Request.Notes;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class DeleteScheduleAssignmentCommandHandler
    : IRequestHandler<DeleteScheduleAssignmentCommand, Result>
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IStaffMemberRepository? _staffRepo;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public DeleteScheduleAssignmentCommandHandler(
        IStaffScheduleAssignmentRepository assignmentRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IStaffMemberRepository? staffRepo = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _assignmentRepo = assignmentRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _staffRepo = staffRepo;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(DeleteScheduleAssignmentCommand command, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                "Invalid schedule assignment identifier."
            );
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        var assignment = await _assignmentRepo.GetByIdAsync(id.Value, ct);
        if (assignment == null || assignment.TenantId != tenantId || assignment.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Schedule assignment not found.");
        }

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepo,
            _scopeResolver,
            _currentUser,
            assignment.StaffMemberId,
            ct,
            ErrorCodes.NotFound,
            "Operational branch scope denies deleting this schedule assignment."
        );
        if (staffAccess.IsFailure)
        {
            return staffAccess.Error;
        }

        _assignmentRepo.Delete(assignment);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
