using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities.Workflows;

/// <summary>
/// A running instance of a workflow definition.
/// Tracks the current step, context data, and execution history.
/// </summary>
public class WorkflowInstance : AuditableEntity<Guid>
{
    /// <summary>
    /// The workflow definition this instance was started from.
    /// </summary>
    public Guid WorkflowDefinitionId { get; set; }

    /// <summary>
    /// Admin or system that triggered this workflow.
    /// </summary>
    public Guid? TriggeredById { get; set; }

    /// <summary>
    /// Display name of the triggering admin/system.
    /// </summary>
    public string? TriggeredByName { get; set; }

    /// <summary>
    /// Current step index in the workflow.
    /// </summary>
    public int CurrentStepIndex { get; set; } = 0;

    /// <summary>
    /// Current instance status.
    /// </summary>
    public WorkflowStatus Status { get; set; } = WorkflowStatus.Pending;

    /// <summary>
    /// JSON context data passed through steps (trigger entity data, accumulated values).
    /// </summary>
    public string ContextJson { get; set; } = "{}";

    /// <summary>
    /// Timestamp when the workflow started executing.
    /// </summary>
    public DateTime? StartedAt { get; set; }

    /// <summary>
    /// Timestamp when the workflow finished (completed, failed, or cancelled).
    /// </summary>
    public DateTime? CompletedAt { get; set; }

    /// <summary>
    /// Entity type that triggered the workflow (e.g., "Admin", "Tenant").
    /// </summary>
    public string? TriggerEntityType { get; set; }

    /// <summary>
    /// Entity ID that triggered the workflow.
    /// </summary>
    public Guid? TriggerEntityId { get; set; }

    /// <summary>
    /// Error message if the workflow failed.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Tenant context.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Navigation property.
    /// </summary>
    public virtual WorkflowDefinition WorkflowDefinition { get; set; } = default!;

    /// <summary>
    /// Navigation: approval decisions for this instance.
    /// </summary>
    public virtual ICollection<WorkflowApproval> Approvals { get; set; } = new List<WorkflowApproval>();
}
