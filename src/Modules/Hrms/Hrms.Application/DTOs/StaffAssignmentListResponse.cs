namespace Hrms.Application.DTOs;

/// <summary>
/// StaffAssignment list response DTO (used in paginated lists)
/// </summary>
public sealed record StaffAssignmentListResponse(
    string Id,
    string StaffMemberId,
    string OrganizationUnitId,
    string AssignmentType,
    DateTime ValidFrom,
    DateTime? ValidTo
);
