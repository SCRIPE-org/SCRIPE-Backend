namespace OrganizationCore.Application.DTOs;

public sealed record TeamMemberResponse(
    string Id,
    string TeamId,
    string UserId,
    string? StaffMemberId,
    bool IsLead,
    DateTime ValidFromUtc,
    DateTime? ValidToUtc,
    bool IsActive
);

public sealed record UpsertTeamMemberRequest(
    string UserId,
    string? StaffMemberId = null,
    bool IsLead = false,
    DateTime? ValidFromUtc = null,
    DateTime? ValidToUtc = null
);
