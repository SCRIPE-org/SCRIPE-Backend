using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Request payload for reassigning an Opportunity owner or team.
/// </summary>
public sealed record AssignOpportunityOwnerRequestDto(
    string OwnerUserId,
    string? OwnerTeamId = null,
    string? AssignmentReason = null,
    string ExpectedRowVersion = ""
);
