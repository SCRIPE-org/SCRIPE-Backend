using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Flat stage-history projection model structured for zero-allocation compile-time projection to <see cref="DTOs.Opportunities.CrmOpportunityStageHistoryDto"/> via AstraFlow [AstraGenerateMapping].
/// Inherits directly from System.Object per AFM001 source generator invariants.
/// </summary>
public sealed class CrmOpportunityStageHistoryModel
{
    public string Id { get; set; } = string.Empty;
    public string OpportunityId { get; set; } = string.Empty;
    public string PipelineId { get; set; } = string.Empty;
    public int PipelineVersion { get; set; }
    public string? FromStageKey { get; set; }
    public string ToStageKey { get; set; } = string.Empty;
    public string? FromStageLabelEnSnapshot { get; set; }
    public string? FromStageLabelArSnapshot { get; set; }
    public string ToStageLabelEnSnapshot { get; set; } = string.Empty;
    public string? ToStageLabelArSnapshot { get; set; }
    public OpportunityStatus FromStatus { get; set; }
    public OpportunityStatus ToStatus { get; set; }
    public OpportunityStageTransitionKind TransitionKind { get; set; }
    public bool UsedStageOverride { get; set; }
    public string? Reason { get; set; }
    public string ActorUserId { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; }
}
