using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public sealed class CreateShiftAssignmentCommandHandler
    : IRequestHandler<CreateShiftAssignmentCommand, Result<string>>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IShiftTemplateRepository _shiftRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public CreateShiftAssignmentCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        IStaffMemberRepository staffRepo,
        IShiftTemplateRepository shiftRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _assignmentRepo = assignmentRepo;
        _staffRepo = staffRepo;
        _shiftRepo = shiftRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<string>> Handle(
        CreateShiftAssignmentCommand command,
        CancellationToken ct
    )
    {
        var req = command.Request;
        var tenantId = _currentUser.TenantId;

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

    public UpdateShiftAssignmentCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        IShiftTemplateRepository shiftRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _assignmentRepo = assignmentRepo;
        _shiftRepo = shiftRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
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

        var assignment = await _assignmentRepo.GetByIdAsync(id.Value, ct);
        if (
            assignment == null
            || assignment.TenantId != _currentUser.TenantId
            || assignment.IsDeleted
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift assignment not found.");
        }

        var shift = await _shiftRepo.GetByIdAsync(shiftTemplateId.Value, ct);
        if (shift == null || shift.TenantId != _currentUser.TenantId || shift.IsDeleted)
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

    public DeleteShiftAssignmentCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _assignmentRepo = assignmentRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result> Handle(DeleteShiftAssignmentCommand command, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(command.Id);
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid shift assignment identifier.");
        }

        var assignment = await _assignmentRepo.GetByIdAsync(id.Value, ct);
        if (
            assignment == null
            || assignment.TenantId != _currentUser.TenantId
            || assignment.IsDeleted
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift assignment not found.");
        }

        _assignmentRepo.Delete(assignment);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class BulkAssignShiftCommandHandler
    : IRequestHandler<BulkAssignShiftCommand, Result<int>>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IShiftTemplateRepository _shiftRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public BulkAssignShiftCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        IStaffMemberRepository staffRepo,
        IShiftTemplateRepository shiftRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _assignmentRepo = assignmentRepo;
        _staffRepo = staffRepo;
        _shiftRepo = shiftRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<int>> Handle(BulkAssignShiftCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var tenantId = _currentUser.TenantId;

        var shiftTemplateId = _idEncryption.TryDecrypt(req.ShiftTemplateId);
        if (!shiftTemplateId.HasValue || shiftTemplateId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid shift template identifier.");
        }

        var staffIds = new List<Guid>(req.StaffMemberIds.Count);
        foreach (var encStaffId in req.StaffMemberIds)
        {
            var decStaffId = _idEncryption.TryDecrypt(encStaffId);
            if (!decStaffId.HasValue || decStaffId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    "Invalid staff member identifier in batch."
                );
            }
            staffIds.Add(decStaffId.Value);
        }

        var shift = await _shiftRepo.GetByIdAsync(shiftTemplateId.Value, ct);
        if (shift == null || shift.TenantId != tenantId || shift.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift template not found.");
        }

        int count = 0;
        for (var date = req.StartDate; date <= req.EndDate; date = date.AddDays(1))
        {
            int dow = (int)date.DayOfWeek;
            if (req.DaysOfWeek != null && req.DaysOfWeek.Count > 0 && !req.DaysOfWeek.Contains(dow))
            {
                continue;
            }

            foreach (var staffId in staffIds)
            {
                var staff = await _staffRepo.GetByIdAsync(staffId, ct);
                if (staff == null || staff.TenantId != tenantId || staff.IsDeleted)
                    continue;

                var existing = await _assignmentRepo.GetByStaffMemberAndDateAsync(
                    staffId,
                    date,
                    ct
                );
                if (existing != null)
                {
                    existing.ShiftTemplateId = shiftTemplateId.Value;
                    existing.Notes = req.Notes;
                }
                else
                {
                    var assignment = new StaffShiftAssignment
                    {
                        TenantId = tenantId,
                        StaffMemberId = staffId,
                        ShiftTemplateId = shiftTemplateId.Value,
                        Date = date,
                        Notes = req.Notes,
                    };

                    await _assignmentRepo.AddAsync(assignment, ct);
                }
                count++;
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result<int>.Success(count);
    }
}
