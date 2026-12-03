using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

public sealed class GetStaffScheduleAssignmentsQueryHandler : IRequestHandler<GetStaffScheduleAssignmentsQuery, Result<List<StaffScheduleAssignmentResponse>>>
{
    private readonly IStaffScheduleAssignmentRepository _assignmentRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetStaffScheduleAssignmentsQueryHandler(
        IStaffScheduleAssignmentRepository assignmentRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption)
    {
        _assignmentRepo = assignmentRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<StaffScheduleAssignmentResponse>>> Handle(GetStaffScheduleAssignmentsQuery query, CancellationToken ct)
    {
        var staffMemberId = _idEncryption.TryDecrypt(query.StaffMemberId);
        if (!staffMemberId.HasValue || staffMemberId.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid staff member identifier.");
        }

        var assignments = await _assignmentRepo.GetByStaffMemberIdAsync(staffMemberId.Value, ct);
        var responses = assignments
            .Where(a => a.TenantId == _currentUser.TenantId)
            .Select(a => new StaffScheduleAssignmentResponse(
                _idEncryption.Encrypt(a.Id),
                _idEncryption.Encrypt(a.StaffMemberId),
                a.StaffMember != null ? $"{a.StaffMember.FirstName} {a.StaffMember.LastName}".Trim() : "—",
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

public sealed class GetStaffShiftAssignmentsQueryHandler : IRequestHandler<GetStaffShiftAssignmentsQuery, Result<List<StaffShiftAssignmentResponse>>>
{
    private readonly IStaffShiftAssignmentRepository _assignmentRepo;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetStaffShiftAssignmentsQueryHandler(
        IStaffShiftAssignmentRepository assignmentRepo,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption)
    {
        _assignmentRepo = assignmentRepo;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<StaffShiftAssignmentResponse>>> Handle(GetStaffShiftAssignmentsQuery query, CancellationToken ct)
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
            ct);

        var responses = assignments
            .Where(a => a.TenantId == _currentUser.TenantId)
            .Select(a => new StaffShiftAssignmentResponse(
                _idEncryption.Encrypt(a.Id),
                _idEncryption.Encrypt(a.StaffMemberId),
                a.StaffMember != null ? $"{a.StaffMember.FirstName} {a.StaffMember.LastName}".Trim() : "—",
                a.StaffMember?.EmployeeCode ?? "—",
                _idEncryption.Encrypt(a.ShiftTemplateId),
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
