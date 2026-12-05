namespace Hrms.Application.DTOs;

/// <summary>
/// EmploymentRecord list response DTO (used in paginated lists)
/// </summary>
public sealed record EmploymentRecordListResponse(
    string Id,
    string StaffMemberId,
    string EmploymentType,
    DateTime StartDate,
    DateTime? EndDate,
    string? StaffMemberCode = null,
    string? StaffMemberName = null
);
