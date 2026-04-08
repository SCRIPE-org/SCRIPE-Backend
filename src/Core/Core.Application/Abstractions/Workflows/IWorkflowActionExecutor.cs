using Core.Domain.Enums;

namespace Core.Application.Abstractions.Workflows;

/// <summary>
/// Executes automated workflow step actions (send notifications, call integrations, update entities).
/// </summary>
public interface IWorkflowActionExecutor
{
    /// <summary>
    /// Execute a workflow action step.
    /// </summary>
    /// <param name="stepType">The type of step to execute.</param>
    /// <param name="configJson">Step configuration JSON.</param>
    /// <param name="contextJson">Workflow instance context JSON.</param>
    /// <param name="tenantId">Tenant context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Updated context JSON with any output values.</returns>
    Task<ActionExecutionResult> ExecuteAsync(
        WorkflowStepType stepType,
        string configJson,
        string contextJson,
        Guid? tenantId = null,
        CancellationToken ct = default);
}

/// <summary>
/// Result of executing a workflow action.
/// </summary>
public record ActionExecutionResult
{
    /// <summary>Whether the action completed successfully.</summary>
    public bool Success { get; init; }

    /// <summary>Updated context JSON with output values from the action.</summary>
    public string UpdatedContextJson { get; init; } = "{}";

    /// <summary>Error message if the action failed.</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>Duration of the action in milliseconds.</summary>
    public int DurationMs { get; init; }
}
