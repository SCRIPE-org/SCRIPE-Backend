using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CRM.Domain.Enums;

namespace CRM.Domain.Entities;

/// <summary>
/// Append-only stage history for CRM Opportunity transitions (C1-B4).
/// Captures transition label snapshots and pipeline version atomically.
/// </summary>
public class CrmOpportunityStageHistory : Entity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid OpportunityId { get; set; }
    public Guid PipelineId { get; set; }
    public int PipelineVersion { get; set; }

    public string? FromStageKey { get; set; }
    public string ToStageKey { get; set; } = null!;

    public string? FromStageLabelEnSnapshot { get; set; }
    public string? FromStageLabelArSnapshot { get; set; }
    public string ToStageLabelEnSnapshot { get; set; } = null!;
    public string? ToStageLabelArSnapshot { get; set; }

    public OpportunityStatus FromStatus { get; set; }
    public OpportunityStatus ToStatus { get; set; }

    public OpportunityStageTransitionKind TransitionKind { get; set; }
    public bool UsedStageOverride { get; set; }
    public string? Reason { get; set; }

    public Guid ActorUserId { get; set; }
    public DateTime OccurredAtUtc { get; set; }
}
