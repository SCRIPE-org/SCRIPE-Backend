namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// DTO representing a stakeholder role on a deal's buying committee.
/// </summary>
public sealed record CrmDealContactRoleDto(
    string Id,
    string OpportunityId,
    string CanonicalContactId,
    string StakeholderRole,
    bool IsPrimary,
    string? Notes,
    DateTime CreatedAt,
    string? ContactDisplayName = null,
    string? Email = null,
    string? JobTitle = null
);
