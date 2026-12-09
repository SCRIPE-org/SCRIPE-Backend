using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Opportunities;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Records a persistent, payload-bound commercial approval or rejection decision on an opportunity transition.
/// </summary>
public sealed record RecordOpportunityApprovalCommand(
    string OpportunityId,
    string ToStageKey,
    string RoleKey,
    string Status = "Approved",
    string? TransitionId = null,
    string? DecisionNotes = null,
    string? IdempotencyKey = null
) : ICommand<CrmApprovalDecisionDto>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string[] CachePrefixesToInvalidate => ["Crm:"];
}
