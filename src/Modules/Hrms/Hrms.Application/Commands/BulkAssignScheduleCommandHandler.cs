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
/// Bulk-assigns a work schedule to multiple staff members atomically, failing closed if any target
/// staff member lies outside the caller's authorized operational branch scope.
/// </summary>
public sealed class BulkAssignScheduleCommandHandler
    : IRequestHandler<BulkAssignScheduleCommand, Result<int>>
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IWorkScheduleRepository _scheduleRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public BulkAssignScheduleCommandHandler(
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

    public async Task<Result<int>> Handle(BulkAssignScheduleCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);

        var workScheduleId = _idEncryption.TryDecrypt(req.WorkScheduleId);
        if (!workScheduleId.HasValue || workScheduleId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid work schedule identifier.");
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

        var schedule = await _scheduleRepo.GetByIdAsync(workScheduleId.Value, ct);
        if (schedule == null || schedule.TenantId != tenantId || schedule.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, "Work schedule not found.");
        }

        var authorizedStaffIds = new List<Guid>(staffIds.Count);
        foreach (var staffId in staffIds)
        {
            var staff = await _staffRepo.GetByIdAsync(staffId, ct);
            if (staff == null || staff.TenantId != tenantId || staff.IsDeleted)
                continue;

            var accessError = await HrmsBranchScopeHelper.EnsureCanAccessLoadedStaffAsync(
                staff,
                _scopeResolver,
                _currentUser,
                ct,
                "Operational branch scope denies bulk schedule assignment for one or more staff members."
            );
            if (accessError is not null)
            {
                return accessError;
            }

            authorizedStaffIds.Add(staffId);
        }

        int count = 0;
        foreach (var staffId in authorizedStaffIds)
        {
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
                WorkScheduleId = workScheduleId.Value,
                EffectiveStartDate = req.EffectiveStartDate,
                EffectiveEndDate = req.EffectiveEndDate,
                IsPrimary = req.IsPrimary,
                IsActive = true,
                Notes = req.Notes,
            };

            await _assignmentRepo.AddAsync(assignment, ct);
            count++;
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result<int>.Success(count);
    }
}
