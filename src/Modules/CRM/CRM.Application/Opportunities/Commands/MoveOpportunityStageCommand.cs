using Core.Application.Abstractions;
using CRM.Application.Opportunities.DTOs;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Command to transition an Opportunity to an active pipeline stage.
/// </summary>
public sealed record MoveOpportunityStageCommand(
    string OpportunityId,
    string TargetStageKey,
    string? Reason = null,
    string ExpectedRowVersion = "",
    string IdempotencyKey = ""
) : ICommand<CrmOpportunityDto>, IRequireFeature, IHasRestrictableFields
{
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.opportunities";
}
