namespace Hrms.Application.DTOs;

/// <summary>
/// Qualification list response DTO (used in paginated lists)
/// </summary>
public sealed record QualificationListResponse(
    string Id,
    string StaffMemberId,
    string Title,
    string? Institution,
    DateTime? AwardedOn
);
