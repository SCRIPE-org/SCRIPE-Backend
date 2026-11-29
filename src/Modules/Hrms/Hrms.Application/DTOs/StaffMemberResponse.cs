namespace Hrms.Application.DTOs;

/// <summary>
/// StaffMember detail response DTO
/// </summary>
public sealed record StaffMemberResponse(
    string Id,
    string? IdentityUserId,
    string FirstName,
    string LastName,
    string? Email,
    string? JobTitle,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
