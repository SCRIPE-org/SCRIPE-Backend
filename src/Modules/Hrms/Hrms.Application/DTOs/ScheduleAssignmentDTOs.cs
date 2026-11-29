namespace Hrms.Application.DTOs;

public record StaffScheduleAssignmentResponse(
    Guid Id,
    Guid StaffMemberId,
    string StaffMemberName,
    string EmployeeCode,
    Guid WorkScheduleId,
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
    Guid StaffMemberId,
    Guid WorkScheduleId,
    DateOnly EffectiveStartDate,
    DateOnly? EffectiveEndDate,
    bool IsPrimary = true,
    string? Notes = null
);

public record UpdateScheduleAssignmentRequest(
    Guid WorkScheduleId,
    DateOnly EffectiveStartDate,
    DateOnly? EffectiveEndDate,
    bool IsPrimary = true,
    bool IsActive = true,
    string? Notes = null
);

public record BulkAssignScheduleRequest(
    List<Guid> StaffMemberIds,
    Guid WorkScheduleId,
    DateOnly EffectiveStartDate,
    DateOnly? EffectiveEndDate,
    bool IsPrimary = true,
    string? Notes = null
);
