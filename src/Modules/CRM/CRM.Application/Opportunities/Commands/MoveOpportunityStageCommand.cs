using Core.Application.Abstractions;
using CRM.Application.Opportunities.DTOs;
using Core.Application.Idempotency;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Command to transition an Opportunity to an active pipeline stage.
/// </summary>
public sealed record MoveOpportunityStageCommand(
    string OpportunityId,
    string TargetStageKey,
    string? Reason = null,
    string ExpectedRowVersion = "",
    string IdempotencyKey = "",
    string? PartyId = null,
    string? AccountId = null,
    decimal? EstimatedAmount = null,
    DateTime? TargetCloseDate = null,
    string? PrimaryContactRole = null,
    bool? SolutionFitConfirmed = null,
    string? StageTransitionNote = null,
    IReadOnlyDictionary<string, string>? CustomFields = null
) : ICommand<CrmOpportunityDto>, IRequireFeature, IHasRestrictableFields, Core.Application.Idempotency.IIdempotentCommand{
    public string IdempotencyKey { get; init; } = Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.opportunities";
}

