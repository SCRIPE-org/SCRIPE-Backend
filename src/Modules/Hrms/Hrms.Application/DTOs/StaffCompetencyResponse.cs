namespace Hrms.Application.DTOs;

/// <summary>
/// StaffCompetency detail response DTO
/// </summary>
public sealed record StaffCompetencyResponse(
    string Id,
    string StaffMemberId,
    string CompetencyName,
    string Level,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
