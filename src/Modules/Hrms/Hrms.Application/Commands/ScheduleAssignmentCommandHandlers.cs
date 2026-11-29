using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.Abstractions;
using Hrms.Domain.Entities;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Commands;

public class CreateScheduleAssignmentCommandHandler : IRequestHandler<CreateScheduleAssignmentCommand, Result<Guid>>
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IWorkScheduleRepository _scheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public CreateScheduleAssignmentCommandHandler(
        IStaffScheduleAssignmentRepository assignmentRepo,
        IStaffMemberRepository staffRepo,
        IWorkScheduleRepository scheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _assignmentRepo = assignmentRepo;
        _staffRepo = staffRepo;
        _scheduleRepo = scheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<Guid>> Handle(CreateScheduleAssignmentCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var tenantId = _currentUser.TenantId;

        var staff = await _staffRepo.GetByIdAsync(req.StaffMemberId, ct);
        if (staff == null || staff.TenantId != tenantId || staff.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Staff member not found or does not belong to your tenant.");
        }

        var schedule = await _scheduleRepo.GetByIdAsync(req.WorkScheduleId, ct);
        if (schedule == null || schedule.TenantId != tenantId || schedule.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found or does not belong to your tenant.");
        }

        if (req.IsPrimary)
        {
            // If primary, deactivate or set end date for overlapping primary assignments
            var existing = await _assignmentRepo.GetByStaffMemberIdAsync(req.StaffMemberId, ct);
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
            StaffMemberId = req.StaffMemberId,
            WorkScheduleId = req.WorkScheduleId,
            EffectiveStartDate = req.EffectiveStartDate,
            EffectiveEndDate = req.EffectiveEndDate,
            IsPrimary = req.IsPrimary,
            IsActive = true,
            Notes = req.Notes
        };

        await _assignmentRepo.AddAsync(assignment, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<Guid>.Success(assignment.Id);
    }
}

public class UpdateScheduleAssignmentCommandHandler : IRequestHandler<UpdateScheduleAssignmentCommand, Result>
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly IWorkScheduleRepository _scheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public UpdateScheduleAssignmentCommandHandler(
        IStaffScheduleAssignmentRepository assignmentRepo,
        IWorkScheduleRepository scheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _assignmentRepo = assignmentRepo;
        _scheduleRepo = scheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(UpdateScheduleAssignmentCommand command, CancellationToken ct)
    {
        var assignment = await _assignmentRepo.GetByIdAsync(command.Id, ct);
        if (assignment == null || assignment.TenantId != _currentUser.TenantId || assignment.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Schedule assignment not found.");
        }

        var schedule = await _scheduleRepo.GetByIdAsync(command.Request.WorkScheduleId, ct);
        if (schedule == null || schedule.TenantId != _currentUser.TenantId || schedule.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found.");
        }

        assignment.WorkScheduleId = command.Request.WorkScheduleId;
        assignment.EffectiveStartDate = command.Request.EffectiveStartDate;
        assignment.EffectiveEndDate = command.Request.EffectiveEndDate;
        assignment.IsPrimary = command.Request.IsPrimary;
        assignment.IsActive = command.Request.IsActive;
        assignment.Notes = command.Request.Notes;

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public class DeleteScheduleAssignmentCommandHandler : IRequestHandler<DeleteScheduleAssignmentCommand, Result>
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public DeleteScheduleAssignmentCommandHandler(
        IStaffScheduleAssignmentRepository assignmentRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _assignmentRepo = assignmentRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(DeleteScheduleAssignmentCommand command, CancellationToken ct)
    {
        var assignment = await _assignmentRepo.GetByIdAsync(command.Id, ct);
        if (assignment == null || assignment.TenantId != _currentUser.TenantId || assignment.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Schedule assignment not found.");
        }

        _assignmentRepo.Delete(assignment);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public class BulkAssignScheduleCommandHandler : IRequestHandler<BulkAssignScheduleCommand, Result<int>>
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IWorkScheduleRepository _scheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;

    public BulkAssignScheduleCommandHandler(
        IStaffScheduleAssignmentRepository assignmentRepo,
        IStaffMemberRepository staffRepo,
        IWorkScheduleRepository scheduleRepo,
        IHrmsUnitOfWork unitOfWork,
        ICurrentUser currentUser)
    {
        _assignmentRepo = assignmentRepo;
        _staffRepo = staffRepo;
        _scheduleRepo = scheduleRepo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
    }

    public async Task<Result<int>> Handle(BulkAssignScheduleCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var tenantId = _currentUser.TenantId;

        var schedule = await _scheduleRepo.GetByIdAsync(req.WorkScheduleId, ct);
        if (schedule == null || schedule.TenantId != tenantId || schedule.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found.");
        }

        int count = 0;
        foreach (var staffId in req.StaffMemberIds)
        {
            var staff = await _staffRepo.GetByIdAsync(staffId, ct);
            if (staff == null || staff.TenantId != tenantId || staff.IsDeleted) continue;

            if (req.IsPrimary)
            {
                var existing = await _assignmentRepo.GetByStaffMemberIdAsync(staffId, ct);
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
                StaffMemberId = staffId,
                WorkScheduleId = req.WorkScheduleId,
                EffectiveStartDate = req.EffectiveStartDate,
                EffectiveEndDate = req.EffectiveEndDate,
                IsPrimary = req.IsPrimary,
                IsActive = true,
                Notes = req.Notes
            };

            await _assignmentRepo.AddAsync(assignment, ct);
            count++;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result<int>.Success(count);
    }
}
