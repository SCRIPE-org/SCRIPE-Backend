using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities.Workflows;

/// <summary>
/// Defines a reusable workflow template with trigger events and step definitions.
/// Workflows are tenant-scoped and version-tracked.
/// </summary>
public class WorkflowDefinition : AuditableEntity<Guid>
{
    /// <summary>
    /// Workflow display name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Description of what this workflow automates.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Domain event that triggers this workflow (e.g., "AdminCreated", "TenantUpdated").
    /// </summary>
    public string TriggerEvent { get; set; } = string.Empty;

    /// <summary>
    /// JSON array of workflow step definitions.
    /// Each step defines type, config, and routing logic.
    /// </summary>
    public string StepsJson { get; set; } = "[]";

    /// <summary>
    /// Whether this workflow is currently active and will trigger on events.
    /// </summary>
    public bool IsActive { get; set; } = false;

    /// <summary>
    /// Version number (incremented on each update for audit trail).
    /// </summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// Category for organization (e.g., "Onboarding", "Compliance", "Notifications").
    /// </summary>
    public string? Category { get; set; }

    /// <summary>
    /// Maximum time in minutes before the entire workflow times out (0 = no timeout).
    /// </summary>
    public int MaxDurationMinutes { get; set; } = 0;

    /// <summary>
    /// Tenant that owns this workflow definition.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Total number of times this workflow has been triggered.
    /// </summary>
    public int ExecutionCount { get; set; } = 0;

    /// <summary>
    /// Navigation: running instances of this workflow.
    /// </summary>
    public virtual ICollection<WorkflowInstance> Instances { get; set; } = new List<WorkflowInstance>();
}
