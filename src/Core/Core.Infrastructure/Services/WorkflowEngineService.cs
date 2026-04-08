using Core.Application.Abstractions.Workflows;
using Core.Domain.Entities.Workflows;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Default workflow engine implementation.
/// Manages workflow instance lifecycles — start, advance, approve, reject, cancel.
/// In production, instances are persisted via DbContext.
/// </summary>
public class WorkflowEngineService : IWorkflowEngine
{
    private readonly IConditionEvaluator _conditionEvaluator;
    private readonly IWorkflowActionExecutor _actionExecutor;
    private readonly ILogger<WorkflowEngineService> _logger;

    // In-memory store — in production, replace with DbContext queries
    private readonly List<WorkflowInstance> _instances = [];
    private readonly List<WorkflowDefinition> _definitions = [];
    private readonly object _lock = new();

    public WorkflowEngineService(
        IConditionEvaluator conditionEvaluator,
        IWorkflowActionExecutor actionExecutor,
        ILogger<WorkflowEngineService> logger)
    {
        _conditionEvaluator = conditionEvaluator;
        _actionExecutor = actionExecutor;
        _logger = logger;
    }

    public Task<WorkflowInstance> StartAsync(
        Guid definitionId, string contextJson, Guid? triggeredById = null, CancellationToken ct = default)
    {
        var instance = new WorkflowInstance
        {
            Id = Guid.NewGuid(),
            WorkflowDefinitionId = definitionId,
            Status = WorkflowStatus.Running,
            CurrentStepIndex = 0,
            ContextJson = contextJson,
            TriggeredById = triggeredById,
            StartedAt = DateTime.UtcNow,
        };

        lock (_lock) { _instances.Add(instance); }

        _logger.LogInformation(
            "Workflow instance {InstanceId} started for definition {DefinitionId}",
            instance.Id, definitionId);

        return Task.FromResult(instance);
    }

    public Task<WorkflowInstance> AdvanceAsync(Guid instanceId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var instance = _instances.FirstOrDefault(i => i.Id == instanceId)
                ?? throw new InvalidOperationException($"Workflow instance {instanceId} not found.");

            if (instance.Status != WorkflowStatus.Running && instance.Status != WorkflowStatus.WaitingForApproval)
                throw new InvalidOperationException($"Cannot advance workflow in status {instance.Status}.");

            instance.CurrentStepIndex++;

            _logger.LogInformation(
                "Workflow instance {InstanceId} advanced to step {StepIndex}",
                instanceId, instance.CurrentStepIndex);

            return Task.FromResult(instance);
        }
    }

    public Task<WorkflowInstance> ApproveStepAsync(
        Guid instanceId, Guid approverId, string? comment = null, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var instance = _instances.FirstOrDefault(i => i.Id == instanceId)
                ?? throw new InvalidOperationException($"Workflow instance {instanceId} not found.");

            var approval = new WorkflowApproval
            {
                Id = Guid.NewGuid(),
                WorkflowInstanceId = instanceId,
                StepIndex = instance.CurrentStepIndex,
                Decision = ApprovalDecision.Approved,
                ApproverId = approverId,
                Comment = comment,
                DecidedAt = DateTime.UtcNow,
            };

            instance.Approvals.Add(approval);
            instance.Status = WorkflowStatus.Running;
            instance.CurrentStepIndex++;

            _logger.LogInformation(
                "Workflow instance {InstanceId} step {StepIndex} approved by {ApproverId}",
                instanceId, approval.StepIndex, approverId);

            return Task.FromResult(instance);
        }
    }

    public Task<WorkflowInstance> RejectStepAsync(
        Guid instanceId, Guid approverId, string? comment = null, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var instance = _instances.FirstOrDefault(i => i.Id == instanceId)
                ?? throw new InvalidOperationException($"Workflow instance {instanceId} not found.");

            var approval = new WorkflowApproval
            {
                Id = Guid.NewGuid(),
                WorkflowInstanceId = instanceId,
                StepIndex = instance.CurrentStepIndex,
                Decision = ApprovalDecision.Rejected,
                ApproverId = approverId,
                Comment = comment,
                DecidedAt = DateTime.UtcNow,
            };

            instance.Approvals.Add(approval);
            instance.Status = WorkflowStatus.Failed;
            instance.CompletedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "Workflow instance {InstanceId} step {StepIndex} rejected by {ApproverId}",
                instanceId, approval.StepIndex, approverId);

            return Task.FromResult(instance);
        }
    }

    public Task CancelAsync(Guid instanceId, string? reason = null, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var instance = _instances.FirstOrDefault(i => i.Id == instanceId)
                ?? throw new InvalidOperationException($"Workflow instance {instanceId} not found.");

            instance.Status = WorkflowStatus.Cancelled;
            instance.CompletedAt = DateTime.UtcNow;

            _logger.LogInformation("Workflow instance {InstanceId} cancelled: {Reason}",
                instanceId, reason);
        }
        return Task.CompletedTask;
    }

    public Task<WorkflowInstance?> GetInstanceAsync(Guid instanceId, CancellationToken ct = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_instances.FirstOrDefault(i => i.Id == instanceId));
        }
    }

    public Task<List<WorkflowInstance>> ListInstancesAsync(
        Guid definitionId, WorkflowStatus? status = null, CancellationToken ct = default)
    {
        lock (_lock)
        {
            var query = _instances.Where(i => i.WorkflowDefinitionId == definitionId);
            if (status.HasValue)
                query = query.Where(i => i.Status == status.Value);
            return Task.FromResult(query.OrderByDescending(i => i.StartedAt).ToList());
        }
    }

    public async Task TriggerByEventAsync(
        string eventType, string contextJson, Guid? tenantId = null, CancellationToken ct = default)
    {
        List<WorkflowDefinition> matchingDefs;
        lock (_lock)
        {
            matchingDefs = _definitions
                .Where(d => d.IsActive &&
                    d.TriggerEvent.Equals(eventType, StringComparison.OrdinalIgnoreCase) &&
                    (tenantId == null || d.TenantId == tenantId))
                .ToList();
        }

        foreach (var def in matchingDefs)
        {
            await StartAsync(def.Id, contextJson, null, ct);
        }
    }
}
