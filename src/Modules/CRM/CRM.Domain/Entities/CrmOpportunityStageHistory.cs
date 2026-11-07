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
    /// <summary>
    /// Tenant identifier for multi-tenant data isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Identifier of the parent CRM opportunity.
    /// </summary>
    public Guid OpportunityId { get; set; }

    /// <summary>
    /// Identifier of the commercial pipeline governing this transition.
    /// </summary>
    public Guid PipelineId { get; set; }

    /// <summary>
    /// Version number of the pipeline schema at the moment of transition.
    /// </summary>
    public int PipelineVersion { get; set; }

    /// <summary>
    /// Source stage key before the transition occurred (null for initial creation).
    /// </summary>
    public string? FromStageKey { get; set; }

    /// <summary>
    /// Destination stage key reached after the transition.
    /// </summary>
    public string ToStageKey { get; set; } = null!;

    /// <summary>
    /// English display label snapshot of the source stage.
    /// </summary>
    public string? FromStageLabelEnSnapshot { get; set; }

    /// <summary>
    /// Arabic display label snapshot of the source stage.
    /// </summary>
    public string? FromStageLabelArSnapshot { get; set; }

    /// <summary>
    /// English display label snapshot of the destination stage.
    /// </summary>
    public string ToStageLabelEnSnapshot { get; set; } = null!;

    /// <summary>
    /// Arabic display label snapshot of the destination stage.
    /// </summary>
    public string? ToStageLabelArSnapshot { get; set; }

    /// <summary>
    /// Opportunity status prior to transition.
    /// </summary>
    public OpportunityStatus FromStatus { get; set; }

    /// <summary>
    /// Opportunity status resulting from transition.
    /// </summary>
    public OpportunityStatus ToStatus { get; set; }

    /// <summary>
    /// Semantic nature of this stage transition (e.g. adjacent forward, closed won, reopened).
    /// </summary>
    public OpportunityStageTransitionKind TransitionKind { get; set; }

    /// <summary>
    /// Indicates whether this transition was an administrative override bypassing contiguous ordering.
    /// </summary>
    public bool UsedStageOverride { get; set; }

    /// <summary>
    /// Business reason recorded for administrative overrides, closure, or stage movements.
    /// </summary>
    public string? Reason { get; set; }

    /// <summary>
    /// Identifier of the user account executing this transition.
    /// </summary>
    public Guid ActorUserId { get; set; }

    /// <summary>
    /// UTC timestamp recording exactly when this transition occurred.
    /// </summary>
    public DateTime OccurredAtUtc { get; set; }
}
