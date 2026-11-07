using CRM.Application.DTOs.Opportunities;

namespace CRM.Application.DTOs.Leads;

/// <summary>
/// Combined result returned upon converting a Lead into an Opportunity.
/// </summary>
public sealed record ConvertLeadResultDto(
    CrmLeadDto Lead,
    CrmOpportunityDto Opportunity
);
