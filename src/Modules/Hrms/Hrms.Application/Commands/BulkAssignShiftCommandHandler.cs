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
/// Bulk-assigns a shift template across a date range atomically, failing closed if any target
/// staff member lies outside the caller's authorized operational branch scope.
/// </summary>
public sealed class BulkAssignShiftCommandHandler
    : IRequestHandler<BulkAssignShiftCommand, Result<int>>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly IStaffMemberRepository _staffRepo;
    private readonly IShiftTemplateRepository _shiftRepo;
    private readonly IHrmsUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOperationalScopeAccessResolver? _scopeResolver;

    public BulkAssignShiftCommandHandler(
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

    public async Task<Result<int>> Handle(BulkAssignShiftCommand command, CancellationToken ct)
    {
        var req = command.Request;
        var tenantId = HrmsBranchScopeHelper.ResolveEffectiveTenantId(_currentUser, null);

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
                "Operational branch scope denies bulk shift assignment for one or more staff members."
            );
            if (accessError is not null)
            {
                return accessError;
            }

            authorizedStaffIds.Add(staffId);
        }

        int count = 0;
        for (var date = req.StartDate; date <= req.EndDate; date = date.AddDays(1))
        {
            int dow = (int)date.DayOfWeek;
            if (req.DaysOfWeek != null && req.DaysOfWeek.Count > 0 && !req.DaysOfWeek.Contains(dow))
            {
                continue;
            }

            foreach (var staffId in authorizedStaffIds)
            {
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
