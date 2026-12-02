namespace Hrms.Application.DTOs;

/// <summary>
/// Qualification detail response DTO
/// </summary>
public sealed record QualificationResponse(
    string Id,
    string StaffMemberId,
    string Title,
    string? Institution,
    DateTime? AwardedOn,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
