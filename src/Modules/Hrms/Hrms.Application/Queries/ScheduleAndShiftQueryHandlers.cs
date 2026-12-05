using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetStaffScheduleAssignmentsQueryHandler
    : IRequestHandler<
        GetStaffScheduleAssignmentsQuery,
        Result<List<StaffScheduleAssignmentResponse>>
    >
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetStaffScheduleAssignmentsQueryHandler(
        IStaffScheduleAssignmentRepository assignmentRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _assignmentRepo = assignmentRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<StaffScheduleAssignmentResponse>>> Handle(
        GetStaffScheduleAssignmentsQuery query,
        CancellationToken ct
    )
    {
        var staffMemberId = _idEncryption.TryDecrypt(query.StaffMemberId);
        if (!staffMemberId.HasValue || staffMemberId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid staff member identifier.");
        }

        var assignments = await _assignmentRepo.GetByStaffMemberIdAsync(staffMemberId.Value, ct);
        var scopedSchedules = assignments.Where(a => a.TenantId == _currentUser.TenantId);
        var scheduleDesc = SortCriteriaHelper.IsDescending(query.SortDirection);
        IOrderedEnumerable<Domain.Entities.StaffScheduleAssignment> orderedSchedules =
            SortCriteriaHelper.NormalizeKey(query.SortBy) switch
            {
                "effectivestartdate" => scheduleDesc
                    ? scopedSchedules.OrderByDescending(a => a.EffectiveStartDate)
                    : scopedSchedules.OrderBy(a => a.EffectiveStartDate),
                "effectiveenddate" => scheduleDesc
                    ? scopedSchedules.OrderByDescending(a => a.EffectiveEndDate)
                    : scopedSchedules.OrderBy(a => a.EffectiveEndDate),
                "isprimary" => scheduleDesc
                    ? scopedSchedules.OrderByDescending(a => a.IsPrimary)
                    : scopedSchedules.OrderBy(a => a.IsPrimary),
                "isactive" => scheduleDesc
                    ? scopedSchedules.OrderByDescending(a => a.IsActive)
                    : scopedSchedules.OrderBy(a => a.IsActive),
                "workschedulename" => scheduleDesc
                    ? scopedSchedules.OrderByDescending(
                        a => a.WorkSchedule?.Name ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase
                    )
                    : scopedSchedules.OrderBy(
                        a => a.WorkSchedule?.Name ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase
                    ),
                "createdat" => scheduleDesc
                    ? scopedSchedules.OrderByDescending(a => a.CreatedAt)
                    : scopedSchedules.OrderBy(a => a.CreatedAt),
                _ => scopedSchedules
                    .OrderByDescending(a => a.EffectiveStartDate)
                    .ThenByDescending(a => a.CreatedAt),
            };

        var responses = orderedSchedules
            .ThenBy(a => a.Id)
            .Select(a => new StaffScheduleAssignmentResponse(
                _idEncryption.Encrypt(a.Id),
                _idEncryption.Encrypt(a.StaffMemberId),
                a.StaffMember != null
                    ? $"{a.StaffMember.FirstName} {a.StaffMember.LastName}".Trim()
                    : "—",
                a.StaffMember?.EmployeeCode ?? "—",
                _idEncryption.Encrypt(a.WorkScheduleId),
                a.WorkSchedule?.Name ?? "—",
                a.WorkSchedule?.Code ?? "—",
                a.WorkSchedule?.WeeklyHours ?? 0,
                a.EffectiveStartDate,
                a.EffectiveEndDate,
                a.IsPrimary,
                a.IsActive,
                a.Notes,
                a.CreatedAt,
                a.ModifiedAt
            ))
            .ToList();

        return Result<List<StaffScheduleAssignmentResponse>>.Success(responses);
    }
}

public sealed class GetStaffShiftAssignmentsQueryHandler
    : IRequestHandler<GetStaffShiftAssignmentsQuery, Result<List<StaffShiftAssignmentResponse>>>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetStaffShiftAssignmentsQueryHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _assignmentRepo = assignmentRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<StaffShiftAssignmentResponse>>> Handle(
        GetStaffShiftAssignmentsQuery query,
        CancellationToken ct
    )
    {
        var staffMemberId = _idEncryption.TryDecrypt(query.StaffMemberId);
        if (!staffMemberId.HasValue || staffMemberId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid staff member identifier.");
        }

        var assignments = await _assignmentRepo.GetByStaffMemberAndDateRangeAsync(
            staffMemberId.Value,
            query.StartDate,
            query.EndDate,
            ct
        );

        var scopedShifts = assignments.Where(a => a.TenantId == _currentUser.TenantId);
        var shiftDesc = SortCriteriaHelper.IsDescending(query.SortDirection);
        IOrderedEnumerable<Domain.Entities.StaffShiftAssignment> orderedShifts =
            SortCriteriaHelper.NormalizeKey(query.SortBy) switch
            {
                "date" => shiftDesc
                    ? scopedShifts.OrderByDescending(a => a.Date)
                    : scopedShifts.OrderBy(a => a.Date),
                "shifttemplatename" => shiftDesc
                    ? scopedShifts.OrderByDescending(
                        a => a.ShiftTemplate?.Name ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase
                    )
                    : scopedShifts.OrderBy(
                        a => a.ShiftTemplate?.Name ?? string.Empty,
                        StringComparer.OrdinalIgnoreCase
                    ),
                "durationhours" => shiftDesc
                    ? scopedShifts.OrderByDescending(a => a.ShiftTemplate?.DurationHours ?? 0)
                    : scopedShifts.OrderBy(a => a.ShiftTemplate?.DurationHours ?? 0),
                "createdat" => shiftDesc
                    ? scopedShifts.OrderByDescending(a => a.CreatedAt)
                    : scopedShifts.OrderBy(a => a.CreatedAt),
                _ => scopedShifts.OrderBy(a => a.Date).ThenBy(a => a.CreatedAt),
            };

        var responses = orderedShifts
            .ThenBy(a => a.Id)
            .Select(a => new StaffShiftAssignmentResponse(
                _idEncryption.Encrypt(a.Id),
                _idEncryption.Encrypt(a.StaffMemberId),
                a.StaffMember != null
                    ? $"{a.StaffMember.FirstName} {a.StaffMember.LastName}".Trim()
                    : "—",
                a.StaffMember?.EmployeeCode ?? "—",
                _idEncryption.Encrypt(a.ShiftTemplateId),
                a.ShiftTemplate?.Name ?? "—",
                a.ShiftTemplate?.Code ?? "—",
                a.Date,
                a.CustomStartTime
                    ?? (
                        a.ShiftTemplate != null
                            ? TimeOnly.FromTimeSpan(a.ShiftTemplate.StartTime)
                            : null
                    ),
                a.CustomEndTime
                    ?? (
                        a.ShiftTemplate != null
                            ? TimeOnly.FromTimeSpan(a.ShiftTemplate.EndTime)
                            : null
                    ),
                a.ShiftTemplate?.IsOvernight ?? false,
                a.ShiftTemplate?.DurationHours ?? 0,
                null,
                a.Notes,
                a.CreatedAt,
                a.ModifiedAt
            ))
            .ToList();

        return Result<List<StaffShiftAssignmentResponse>>.Success(responses);
    }
}
