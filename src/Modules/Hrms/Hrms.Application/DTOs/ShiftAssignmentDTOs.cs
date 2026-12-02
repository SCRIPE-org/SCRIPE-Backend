namespace Hrms.Application.DTOs;

public record StaffShiftAssignmentResponse(
    string Id,
    string StaffMemberId,
    string StaffMemberName,
    string EmployeeCode,
    string ShiftTemplateId,
    string ShiftTemplateName,
    string ShiftTemplateCode,
    DateOnly Date,
    TimeOnly? CustomStartTime,
    TimeOnly? CustomEndTime,
    bool IsOvernight,
    decimal DurationHours,
    string? ColorHex,
    string? Notes,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);

public record CreateShiftAssignmentRequest(
    string StaffMemberId,
    string ShiftTemplateId,
    DateOnly Date,
    TimeOnly? CustomStartTime = null,
    TimeOnly? CustomEndTime = null,
    string? Notes = null
);

public record UpdateShiftAssignmentRequest(
    string ShiftTemplateId,
    TimeOnly? CustomStartTime = null,
    TimeOnly? CustomEndTime = null,
    string? Notes = null
);

public record BulkAssignShiftRequest(
    List<string> StaffMemberIds,
    string ShiftTemplateId,
    DateOnly StartDate,
    DateOnly EndDate,
    List<int>? DaysOfWeek = null, // e.g. [0, 1, 2, 3, 4] for Sun-Thu
    string? Notes = null
);
