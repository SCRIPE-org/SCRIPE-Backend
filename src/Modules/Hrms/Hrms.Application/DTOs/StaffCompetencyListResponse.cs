namespace Hrms.Application.DTOs;

/// <summary>
/// StaffCompetency list response DTO (used in paginated lists)
/// </summary>
public sealed record StaffCompetencyListResponse(
    string Id,
    string StaffMemberId,
    string CompetencyName,
    string Level
);
