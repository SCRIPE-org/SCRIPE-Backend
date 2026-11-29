using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public class CreateShiftAssignmentCommandHandler : IRequestHandler<CreateShiftAssignmentCommand, Result<Guid>>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IShiftTemplateRepository _shiftRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public CreateShiftAssignmentCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        IStaffMemberRepository staffRepo,
        IShiftTemplateRepository shiftRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _assignmentRepo = assignmentRepo;
        _staffRepo = staffRepo;
        _shiftRepo = shiftRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<Guid>> Handle(CreateShiftAssignmentCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var tenantId = _currentUser.TenantId;

        var staff = await _staffRepo.GetByIdAsync(req.StaffMemberId, ct);
        if (staff == null || staff.TenantId != tenantId || staff.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Staff member not found or does not belong to your tenant.");
        }

        var shift = await _shiftRepo.GetByIdAsync(req.ShiftTemplateId, ct);
        if (shift == null || shift.TenantId != tenantId || shift.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift template not found or does not belong to your tenant.");
        }

        var existing = await _assignmentRepo.GetByStaffMemberAndDateAsync(req.StaffMemberId, req.Date, ct);
        if (existing != null)
        {
            return Error.Conflict("ShiftAssignmentConflict", "A shift assignment already exists for this staff member on this date.");
        }

        var assignment = new StaffShiftAssignment
        {
            TenantId = tenantId,
            StaffMemberId = req.StaffMemberId,
            ShiftTemplateId = req.ShiftTemplateId,
            Date = req.Date,
            CustomStartTime = req.CustomStartTime,
            CustomEndTime = req.CustomEndTime,
            Notes = req.Notes
        };

        await _assignmentRepo.AddAsync(assignment, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<Guid>.Success(assignment.Id);
    }
}

public class UpdateShiftAssignmentCommandHandler : IRequestHandler<UpdateShiftAssignmentCommand, Result>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly IShiftTemplateRepository _shiftRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateShiftAssignmentCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        IShiftTemplateRepository shiftRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _assignmentRepo = assignmentRepo;
        _shiftRepo = shiftRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateShiftAssignmentCommand command, CancellationToken ct)
    {
        var assignment = await _assignmentRepo.GetByIdAsync(command.Id, ct);
        if (assignment == null || assignment.TenantId != _currentUser.TenantId || assignment.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift assignment not found.");
        }

        var shift = await _shiftRepo.GetByIdAsync(command.Request.ShiftTemplateId, ct);
        if (shift == null || shift.TenantId != _currentUser.TenantId || shift.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift template not found.");
        }

        assignment.ShiftTemplateId = command.Request.ShiftTemplateId;
        assignment.CustomStartTime = command.Request.CustomStartTime;
        assignment.CustomEndTime = command.Request.CustomEndTime;
        assignment.Notes = command.Request.Notes;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public class DeleteShiftAssignmentCommandHandler : IRequestHandler<DeleteShiftAssignmentCommand, Result>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public DeleteShiftAssignmentCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _assignmentRepo = assignmentRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteShiftAssignmentCommand command, CancellationToken ct)
    {
        var assignment = await _assignmentRepo.GetByIdAsync(command.Id, ct);
        if (assignment == null || assignment.TenantId != _currentUser.TenantId || assignment.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Shift assignment not found.");
        }

        _assignmentRepo.Delete(assignment);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public class BulkAssignShiftCommandHandler : IRequestHandler<BulkAssignShiftCommand, Result<int>>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IShiftTemplateRepository _shiftRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public BulkAssignShiftCommandHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        IStaffMemberRepository staffRepo,
        IShiftTemplateRepository shiftRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _assignmentRepo = assignmentRepo;
        _staffRepo = staffRepo;
        _shiftRepo = shiftRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<int>> Handle(BulkAssignShiftCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var tenantId = _currentUser.TenantId;

        var shift = await _shiftRepo.GetByIdAsync(req.ShiftTemplateId, ct);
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

            foreach (var staffId in req.StaffMemberIds)
            {
                var staff = await _staffRepo.GetByIdAsync(staffId, ct);
                if (staff == null || staff.TenantId != tenantId || staff.IsDeleted) continue;

                var existing = await _assignmentRepo.GetByStaffMemberAndDateAsync(staffId, date, ct);
                if (existing != null)
                {
                    existing.ShiftTemplateId = req.ShiftTemplateId;
                    existing.Notes = req.Notes;
                }
                else
                {
                    var assignment = new StaffShiftAssignment
                    {
                        TenantId = tenantId,
                        StaffMemberId = staffId,
                        ShiftTemplateId = req.ShiftTemplateId,
                        Date = date,
                        Notes = req.Notes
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
