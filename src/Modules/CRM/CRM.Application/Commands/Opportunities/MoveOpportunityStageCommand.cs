using Core.Application.Abstractions;
using Core.Application.Idempotency;
using CRM.Application.DTOs.Opportunities;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Command to transition an Opportunity to an active pipeline stage.
/// </summary>
public sealed record MoveOpportunityStageCommand(
    string OpportunityId,
    string TargetStageKey,
    string? Reason = null,
    string ExpectedRowVersion = "",
    string IdempotencyKey = "",
    string? CanonicalContactId = null,
    string? AccountId = null,
    decimal? EstimatedAmount = null,
    [property: RestrictableFieldAlias("ExpectedCloseDate")] DateTime? TargetCloseDate = null,
    string? PrimaryContactRole = null,
    bool? SolutionFitConfirmed = null,
    string? StageTransitionNote = null,
    [property: RestrictableFieldDictionary]
        IReadOnlyDictionary<string, string>? CustomFields = null,
    string? CloseNotes = null,
    string? LossReasonCode = null,
    string? CompetitorName = null,
    decimal? ActualAmount = null,
    string? WinReasonCode = null,
    string? TransitionId = null,
    string? ContactId = null,
    string? OwnerUserId = null,
    decimal? DiscountPercent = null,
    string? NextStepSummary = null
)
    : ICommand<CrmOpportunityDto>,
        IRequireFeature,
        IHasRestrictableFields,
        Core.Application.Idempotency.IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "CRM.Enabled";
    public string RestrictableResource => "crm.opportunities";
}
