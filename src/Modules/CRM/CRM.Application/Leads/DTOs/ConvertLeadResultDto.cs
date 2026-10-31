using CRM.Application.Opportunities.DTOs;

namespace CRM.Application.Leads.DTOs;

/// <summary>
/// Combined result returned upon converting a Lead into an Opportunity.
/// </summary>
public sealed record ConvertLeadResultDto(
    CrmLeadDto Lead,
    CrmOpportunityDto Opportunity
);
