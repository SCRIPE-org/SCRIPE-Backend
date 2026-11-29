using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public class GetStaffScheduleAssignmentsQueryHandler : IRequestHandler<GetStaffScheduleAssignmentsQuery, Result<List<StaffScheduleAssignmentResponse>>>
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly ICurrentUser _currentUser;

    public GetStaffScheduleAssignmentsQueryHandler(
        IStaffScheduleAssignmentRepository assignmentRepo,
        ICurrentUser currentUser)
    {
        _assignmentRepo = assignmentRepo;
        _currentUser = currentUser;
    }

    public async Task<Result<List<StaffScheduleAssignmentResponse>>> Handle(GetStaffScheduleAssignmentsQuery query, CancellationToken ct)
    {
        var assignments = await _assignmentRepo.GetByStaffMemberIdAsync(query.StaffMemberId, ct);
        var responses = assignments
            .Where(a => a.TenantId == _currentUser.TenantId)
            .Select(a => new StaffScheduleAssignmentResponse(
                a.Id,
                a.StaffMemberId,
                a.StaffMember != null ? $"{a.StaffMember.FirstName} {a.StaffMember.LastName}".Trim() : "—",
                a.StaffMember?.EmployeeCode ?? "—",
                a.WorkScheduleId,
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

public class GetStaffShiftAssignmentsQueryHandler : IRequestHandler<GetStaffShiftAssignmentsQuery, Result<List<StaffShiftAssignmentResponse>>>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly ICurrentUser _currentUser;

    public GetStaffShiftAssignmentsQueryHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        ICurrentUser currentUser)
    {
        _assignmentRepo = assignmentRepo;
        _currentUser = currentUser;
    }

    public async Task<Result<List<StaffShiftAssignmentResponse>>> Handle(GetStaffShiftAssignmentsQuery query, CancellationToken ct)
    {
        var assignments = await _assignmentRepo.GetByStaffMemberAndDateRangeAsync(
            query.StaffMemberId,
            query.StartDate,
            query.EndDate,
            ct);

        var responses = assignments
            .Where(a => a.TenantId == _currentUser.TenantId)
            .Select(a => new StaffShiftAssignmentResponse(
                a.Id,
                a.StaffMemberId,
                a.StaffMember != null ? $"{a.StaffMember.FirstName} {a.StaffMember.LastName}".Trim() : "—",
                a.StaffMember?.EmployeeCode ?? "—",
                a.ShiftTemplateId,
                a.ShiftTemplate?.Name ?? "—",
                a.ShiftTemplate?.Code ?? "—",
                a.Date,
                a.CustomStartTime ?? (a.ShiftTemplate != null ? TimeOnly.FromTimeSpan(a.ShiftTemplate.StartTime) : null),
                a.CustomEndTime ?? (a.ShiftTemplate != null ? TimeOnly.FromTimeSpan(a.ShiftTemplate.EndTime) : null),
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
