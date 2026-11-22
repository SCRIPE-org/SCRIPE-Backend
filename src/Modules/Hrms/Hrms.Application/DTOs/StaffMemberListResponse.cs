namespace Hrms.Application.DTOs;

/// <summary>
/// StaffMember list response DTO (used in paginated lists)
/// </summary>
public sealed record StaffMemberListResponse(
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
