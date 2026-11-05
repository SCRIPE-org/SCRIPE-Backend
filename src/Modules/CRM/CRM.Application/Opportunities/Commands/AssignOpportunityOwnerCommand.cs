using Core.Application.Abstractions;
using CRM.Application.Opportunities.DTOs;
using Core.Application.Idempotency;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Command to reassign ownership or team responsibility of an Opportunity.
/// </summary>
public sealed record AssignOpportunityOwnerCommand(
    string OpportunityId,
    string OwnerUserId,
    string? OwnerTeamId = null,
    string? AssignmentReason = null,
    string ExpectedRowVersion = "",
    string IdempotencyKey = ""
) : ICommand<CrmOpportunityDto>, IRequireFeature, IHasRestrictableFields, Core.Application.Idempotency.IIdempotentCommand{
    public string IdempotencyKey { get; init; } = Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.opportunities";
}
