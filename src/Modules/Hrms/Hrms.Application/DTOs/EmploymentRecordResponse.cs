namespace Hrms.Application.DTOs;

/// <summary>
/// EmploymentRecord detail response DTO
/// </summary>
public sealed record EmploymentRecordResponse(
    string Id,
    string StaffMemberId,
    string EmploymentType,
    DateTime StartDate,
    DateTime? EndDate,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    string? StaffMemberCode = null,
    string? StaffMemberName = null
);
