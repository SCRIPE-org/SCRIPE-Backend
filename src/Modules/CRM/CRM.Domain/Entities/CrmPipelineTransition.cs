using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CRM.Domain.Entities;

/// <summary>
/// Directed or multi-source workflow transition between pipeline statuses (`SCRIPE-750` / `SCRIPE-751`).
/// Supports multi-source `FromStageKeys` (`["*"]` or `["stage_a", "stage_b"]`), domain events, triggers, and 4-category rules.
/// </summary>
public class CrmPipelineTransition : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>
    /// Tenant identifier for multi-tenant isolation.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Parent pipeline identifier.
    /// </summary>
    public Guid PipelineId { get; set; }

    /// <summary>
    /// EF Core navigation reference to parent pipeline.
    /// </summary>
    public virtual CrmPipeline Pipeline { get; set; } = null!;

    /// <summary>
    /// English display label of the transition action.
    /// </summary>
    public string NameEn { get; set; } = null!;

    /// <summary>
    /// Arabic display label of the transition action.
    /// </summary>
    public string? NameAr { get; set; }

    /// <summary>
    /// JSON array of source stage keys (`["*"]` for global or `["stage_a", "stage_b"]` for multi-source transitions).
    /// </summary>
    public string FromStageKeysJson { get; set; } = "[\"*\"]";

    /// <summary>
    /// Target destination stage key.
    /// </summary>
    public string ToStageKey { get; set; } = null!;

    /// <summary>
    /// Transition direction ("forward" | "backward" | "global").
    /// </summary>
    public string Direction { get; set; } = "forward";

    /// <summary>
    /// Optional 2D Studio source port identifier.
    /// </summary>
    public string? SourcePort { get; set; }

    /// <summary>
    /// Optional 2D Studio target port identifier.
    /// </summary>
    public string? TargetPort { get; set; }

    /// <summary>
    /// Domain event emitted when transition completes (`GenericEvent`, `DealWonEvent`, `LeadConvertedEvent`, etc.).
    /// </summary>
    public string DomainEventKey { get; set; } = "GenericEvent";

    /// <summary>
    /// Optional JSON array of automated trigger definitions (e.g. Quote Accepted, Activity Completed).
    /// </summary>
    public string? TriggersJson { get; set; }

    /// <summary>
    /// Optional JSON dictionary of key-value metadata properties attached to the transition.
    /// </summary>
    public string? PropertiesJson { get; set; }

    /// <summary>
    /// Child collection of 4-category workflow rules (`Restrict`, `RequestInput`, `ValidateDetails`, `PerformAction`).
    /// </summary>
    public virtual ICollection<CrmPipelineRule> Rules { get; set; } = new List<CrmPipelineRule>();
}
