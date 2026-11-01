using Core.Application.Abstractions;
using CRM.Application.Opportunities.DTOs;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Command to reopen a previously closed Opportunity (PD-3 deterministic restoration).
/// </summary>
public sealed record ReopenOpportunityCommand(
    string OpportunityId,
    string Reason,
    string ExpectedRowVersion = "",
    string IdempotencyKey = ""
) : ICommand<CrmOpportunityDto>, IRequireFeature, IHasRestrictableFields
{
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.opportunities";
}
