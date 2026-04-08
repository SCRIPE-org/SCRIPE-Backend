using Core.Domain.Enums;
using Core.Domain.Primitives;

namespace Core.Domain.Entities.Workflows;

/// <summary>
/// A single step within a workflow definition.
/// Steps form a directed graph with conditional routing.
/// </summary>
public class WorkflowStep : AuditableEntity<Guid>
{
    /// <summary>
    /// The workflow definition this step belongs to.
    /// </summary>
    public Guid WorkflowDefinitionId { get; set; }

    /// <summary>
    /// Zero-based index of this step in the workflow sequence.
    /// </summary>
    public int StepIndex { get; set; }

    /// <summary>
    /// Display name for this step (shown in visual builder).
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Type of action this step performs.
    /// </summary>
    public WorkflowStepType StepType { get; set; }

    /// <summary>
    /// JSON configuration for the step (varies by StepType).
    /// For Approval: approver roles, timeout, auto-escalation.
    /// For Action: entity update config, email template, API call.
    /// For Condition: property, operator, value, true/false paths.
    /// </summary>
    public string ConfigJson { get; set; } = "{}";

    /// <summary>
    /// Step index to go to on approval/success/true (null = next step).
    /// </summary>
    public int? NextStepOnSuccess { get; set; }

    /// <summary>
    /// Step index to go to on rejection/failure/false (null = end workflow).
    /// </summary>
    public int? NextStepOnFailure { get; set; }

    /// <summary>
    /// Timeout in minutes for this step (0 = inherit from definition, -1 = no timeout).
    /// </summary>
    public int TimeoutMinutes { get; set; } = 0;

    /// <summary>
    /// Whether this step is required (workflow cannot be completed without it).
    /// </summary>
    public bool IsRequired { get; set; } = true;

    /// <summary>
    /// X position in the visual workflow builder canvas.
    /// </summary>
    public double? PositionX { get; set; }

    /// <summary>
    /// Y position in the visual workflow builder canvas.
    /// </summary>
    public double? PositionY { get; set; }

    /// <summary>
    /// Navigation property.
    /// </summary>
    public virtual WorkflowDefinition WorkflowDefinition { get; set; } = default!;
}
