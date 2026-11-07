using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Leads;

/// <summary>
/// Request payload for assigning owner/team to a CRM Lead.
/// </summary>
public sealed record AssignLeadOwnerRequestDto(
    string OwnerUserId,
    string? OwnerTeamId = null,
    string? AssignmentReason = null,
    string ExpectedRowVersion = ""
);
