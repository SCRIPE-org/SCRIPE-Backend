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
/// Creates, updates, and deletes staff shift assignments while enforcing operational branch scope.
/// </summary>
public sealed class CreateShiftAssignmentCommandHandler
    : IRequestHandler<CreateShiftAssignmentCommand, Result<string>>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IShiftTemplateRepository _shiftRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public CreateShiftAssignmentCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        IStaffMemberRepository staffRepo,
        IShiftTemplateRepository shiftRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _assignmentRepo = assignmentRepo;
        _staffRepo = staffRepo;
        _shiftRepo = shiftRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result<string>> Handle(
        CreateShiftAssignmentCommand command,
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

        var shiftTemplateId = _idEncryption.TryDecrypt(req.ShiftTemplateId);
        if (!shiftTemplateId.HasValue || shiftTemplateId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid shift template identifier.");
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
            "Operational branch scope denies assigning shifts to this staff member."
        );
        if (accessError is not null)
        {
            return accessError;
        }

        var shift = await _shiftRepo.GetByIdAsync(shiftTemplateId.Value, ct);
        if (shift == null || shift.TenantId != tenantId || shift.IsDeleted)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                "Shift template not found or does not belong to your tenant."
            );
        }

        var existing = await _assignmentRepo.GetByStaffMemberAndDateAsync(
            staffMemberId.Value,
            req.Date,
            ct
        );
        if (existing != null)
        {
            return Error.Conflict(
                "ShiftAssignmentConflict",
                "A shift assignment already exists for this staff member on this date."
            );
        }

        var assignment = new StaffShiftAssignment
        {
            TenantId = tenantId,
            StaffMemberId = staffMemberId.Value,
            ShiftTemplateId = shiftTemplateId.Value,
            Date = req.Date,
            CustomStartTime = req.CustomStartTime,
            CustomEndTime = req.CustomEndTime,
            Notes = req.Notes,
        };

        await _assignmentRepo.AddAsync(assignment, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<string>.Success(_idEncryption.Encrypt(assignment.Id));
    }
}

public sealed class UpdateShiftAssignmentCommandHandler
    : IRequestHandler<UpdateShiftAssignmentCommand, Result>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly IShiftTemplateRepository _shiftRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IStaffMemberRepository? _staffRepo;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public UpdateShiftAssignmentCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        IShiftTemplateRepository shiftRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IStaffMemberRepository? staffRepo = null,
        IOperationalScopeAccessResolver? scopeResolver = null
    )
    {
        _assignmentRepo = assignmentRepo;
        _shiftRepo = shiftRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _staffRepo = staffRepo;
        _scopeResolver = scopeResolver;
    }

    public async Task<Result> Handle(UpdateShiftAssignmentCommand command, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid shift assignment identifier.");
        }

        var shiftTemplateId = _idEncryption.TryDecrypt(command.Request.ShiftTemplateId);
        if (!shiftTemplateId.HasValue || shiftTemplateId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid shift template identifier.");
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        var assignment = await _assignmentRepo.GetByIdAsync(id.Value, ct);
        if (assignment == null || assignment.TenantId != tenantId || assignment.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift assignment not found.");
        }

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepo,
            _scopeResolver,
            _currentUser,
            assignment.StaffMemberId,
            ct,
            ErrorCodes.NotFound,
            "Operational branch scope denies modifying this shift assignment."
        );
        if (staffAccess.IsFailure)
        {
            return staffAccess.Error;
        }

        var shift = await _shiftRepo.GetByIdAsync(shiftTemplateId.Value, ct);
        if (shift == null || shift.TenantId != tenantId || shift.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift template not found.");
        }

        assignment.ShiftTemplateId = shiftTemplateId.Value;
        assignment.CustomStartTime = command.Request.CustomStartTime;
        assignment.CustomEndTime = command.Request.CustomEndTime;
        assignment.Notes = command.Request.Notes;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class DeleteShiftAssignmentCommandHandler
    : IRequestHandler<DeleteShiftAssignmentCommand, Result>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IStaffMemberRepository? _staffRepo;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public DeleteShiftAssignmentCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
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

    public async Task<Result> Handle(DeleteShiftAssignmentCommand command, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid shift assignment identifier.");
        }

        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);
        var assignment = await _assignmentRepo.GetByIdAsync(id.Value, ct);
        if (assignment == null || assignment.TenantId != tenantId || assignment.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift assignment not found.");
        }

        var staffAccess = await HrmsBranchScopeHelper.EnsureCanAccessStaffByIdAsync(
            _staffRepo,
            _scopeResolver,
            _currentUser,
            assignment.StaffMemberId,
            ct,
            ErrorCodes.NotFound,
            "Operational branch scope denies deleting this shift assignment."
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
