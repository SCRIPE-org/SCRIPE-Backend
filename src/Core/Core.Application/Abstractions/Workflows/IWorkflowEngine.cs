using Core.Domain.Entities.Workflows;
using Core.Domain.Enums;

namespace Core.Application.Abstractions.Workflows;

/// <summary>
/// The workflow engine — starts, advances, and completes workflow instances.
/// </summary>
public interface IWorkflowEngine
{
    /// <summary>Start a new workflow instance from a definition, triggered by a domain event.</summary>
    Task<WorkflowInstance> StartAsync(Guid definitionId, string contextJson, Guid? triggeredById = null, CancellationToken ct = default);

    /// <summary>Advance a workflow instance to the next step.</summary>
    Task<WorkflowInstance> AdvanceAsync(Guid instanceId, CancellationToken ct = default);

    /// <summary>Record an approval decision on the current step.</summary>
    Task<WorkflowInstance> ApproveStepAsync(Guid instanceId, Guid approverId, string? comment = null, CancellationToken ct = default);

    /// <summary>Record a rejection decision on the current step.</summary>
    Task<WorkflowInstance> RejectStepAsync(Guid instanceId, Guid approverId, string? comment = null, CancellationToken ct = default);

    /// <summary>Cancel a running workflow instance.</summary>
    Task CancelAsync(Guid instanceId, string? reason = null, CancellationToken ct = default);

    /// <summary>Get the current state of a workflow instance.</summary>
    Task<WorkflowInstance?> GetInstanceAsync(Guid instanceId, CancellationToken ct = default);

    /// <summary>List all instances for a workflow definition.</summary>
    Task<List<WorkflowInstance>> ListInstancesAsync(Guid definitionId, WorkflowStatus? status = null, CancellationToken ct = default);

    /// <summary>List all instances across all definitions with optional status filter.</summary>
    Task<List<WorkflowInstance>> ListAllInstancesAsync(WorkflowStatus? status = null, CancellationToken ct = default);

    /// <summary>Trigger all active workflows that subscribe to the given event.</summary>
    Task TriggerByEventAsync(string eventType, string contextJson, Guid? tenantId = null, CancellationToken ct = default);

    // ── Definition CRUD ──

    /// <summary>List all workflow definitions with optional search.</summary>
    Task<List<WorkflowDefinition>> ListDefinitionsAsync(string? search = null, CancellationToken ct = default);

    /// <summary>Get a workflow definition by ID.</summary>
    Task<WorkflowDefinition?> GetDefinitionAsync(Guid definitionId, CancellationToken ct = default);

    /// <summary>Create a new workflow definition.</summary>
    Task<WorkflowDefinition> CreateDefinitionAsync(string name, string? description, string triggerType, string stepsJson, CancellationToken ct = default);

    /// <summary>Update a workflow definition.</summary>
    Task<WorkflowDefinition?> UpdateDefinitionAsync(Guid definitionId, string name, string? description, bool isActive, string stepsJson, CancellationToken ct = default);

    /// <summary>Delete a workflow definition.</summary>
    Task DeleteDefinitionAsync(Guid definitionId, CancellationToken ct = default);
}
