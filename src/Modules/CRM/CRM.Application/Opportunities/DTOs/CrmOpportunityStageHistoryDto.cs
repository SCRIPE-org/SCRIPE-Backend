using CRM.Domain.Enums;

namespace CRM.Application.Opportunities.DTOs;

/// <summary>
/// Data transfer object for Opportunity stage transition audit entries.
/// </summary>
public sealed record CrmOpportunityStageHistoryDto(
    string Id,
    string OpportunityId,
    string PipelineId,
    int PipelineVersion,
    string? FromStageKey,
    string ToStageKey,
    string? FromStageLabelEnSnapshot,
    string? FromStageLabelArSnapshot,
    string ToStageLabelEnSnapshot,
    string? ToStageLabelArSnapshot,
    OpportunityStatus FromStatus,
    OpportunityStatus ToStatus,
    OpportunityStageTransitionKind TransitionKind,
    bool UsedStageOverride,
    string? Reason,
    string ActorUserId,
    DateTime OccurredAtUtc
);
