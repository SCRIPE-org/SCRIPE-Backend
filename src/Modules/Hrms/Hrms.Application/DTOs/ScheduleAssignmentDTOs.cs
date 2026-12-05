namespace Hrms.Application.DTOs;

public record StaffScheduleAssignmentResponse(
    string Id,
    string StaffMemberId,
    string StaffMemberName,
    string EmployeeCode,
    string WorkScheduleId,
    string WorkScheduleName,
    string WorkScheduleCode,
    decimal WeeklyHours,
    DateOnly EffectiveStartDate,
    DateOnly? EffectiveEndDate,
    bool IsPrimary,
    bool IsActive,
    string? Notes,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public record CreateScheduleAssignmentRequest(
    string StaffMemberId,
    string WorkScheduleId,
    DateOnly EffectiveStartDate,
    DateOnly? EffectiveEndDate,
    bool IsPrimary = true,
    string? Notes = null
);

public record UpdateScheduleAssignmentRequest(
    string WorkScheduleId,
    DateOnly EffectiveStartDate,
    DateOnly? EffectiveEndDate,
    bool IsPrimary = true,
    bool IsActive = true,
    string? Notes = null
);

public record BulkAssignScheduleRequest(
    List<string> StaffMemberIds,
    string WorkScheduleId,
    DateOnly EffectiveStartDate,
    DateOnly? EffectiveEndDate,
    bool IsPrimary = true,
    string? Notes = null
);
