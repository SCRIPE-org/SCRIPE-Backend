using AstraFlow.Mapper;
using CRM.Domain.Enums;

namespace CRM.Application.Mapping;

/// <summary>
/// Compile-time source-generated projection for <see cref="DTOs.Opportunities.CrmOpportunityStageHistoryDto"/>.
/// </summary>
public class CrmOpportunityStageHistoryProjection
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

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityOpportunityStatus)
    )]
    public OpportunityStatus FromStatus { get; set; }

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityOpportunityStatus)
    )]
    public OpportunityStatus ToStatus { get; set; }

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityTransitionKind)
    )]
    public OpportunityStageTransitionKind TransitionKind { get; set; }

    public bool UsedStageOverride { get; set; }
    public string? Reason { get; set; }
    public string ActorUserId { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(CrmOpportunityDtoMapper),
        nameof(CrmOpportunityDtoMapper.IdentityDateTime)
    )]
    public DateTime OccurredAtUtc { get; set; }
}
