using CRM.Domain.Enums;

namespace CRM.Application.DTOs.Opportunities;

/// <summary>
/// Request payload for moving an Opportunity to an active stage.
/// </summary>
public sealed record MoveOpportunityStageRequestDto(
    string TargetStageKey,
    string? Reason = null,
    string ExpectedRowVersion = "",
    string? PartyId = null,
    string? AccountId = null,
    decimal? EstimatedAmount = null,
    DateTime? TargetCloseDate = null,
    string? PrimaryContactRole = null,
    bool? SolutionFitConfirmed = null,
    string? StageTransitionNote = null
);
