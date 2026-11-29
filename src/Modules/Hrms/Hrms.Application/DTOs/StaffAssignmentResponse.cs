namespace Hrms.Application.DTOs;

/// <summary>
/// StaffAssignment detail response DTO
/// </summary>
public sealed record StaffAssignmentResponse(
    string Id,
    string StaffMemberId,
    string OrganizationUnitId,
    string AssignmentType,
    DateTime ValidFrom,
    DateTime? ValidTo,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
