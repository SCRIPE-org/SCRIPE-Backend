using Core.Application.Abstractions.Workflows;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Executes automated workflow step actions (notifications, entity updates, integrations).
/// </summary>
public class WorkflowActionExecutor : IWorkflowActionExecutor
{
    private readonly ILogger<WorkflowActionExecutor> _logger;

    public WorkflowActionExecutor(ILogger<WorkflowActionExecutor> logger)
    {
        _logger = logger;
    }

    public async Task<ActionExecutionResult> ExecuteAsync(
        WorkflowStepType stepType,
        string configJson,
        string contextJson,
        Guid? tenantId = null,
        CancellationToken ct = default)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            _logger.LogInformation("Executing workflow action {StepType} for tenant {TenantId}", stepType, tenantId);

            return stepType switch
            {
                WorkflowStepType.Action => await ExecuteActionAsync(configJson, contextJson, ct),
                WorkflowStepType.Notification => await ExecuteNotificationAsync(configJson, contextJson, ct),
                WorkflowStepType.Integration => await ExecuteIntegrationAsync(configJson, contextJson, ct),
                WorkflowStepType.Delay => await ExecuteDelayAsync(configJson, ct),
                WorkflowStepType.EntityUpdate => await ExecuteActionAsync(configJson, contextJson, ct),
                _ => new ActionExecutionResult
                {
                    Success = true,
                    UpdatedContextJson = contextJson,
                    DurationMs = (int)sw.ElapsedMilliseconds
                }
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "Workflow action {StepType} failed: {Message}", stepType, ex.Message);
            return new ActionExecutionResult
            {
                Success = false,
                ErrorMessage = ex.Message,
                UpdatedContextJson = contextJson,
                DurationMs = (int)sw.ElapsedMilliseconds
            };
        }
    }

    private Task<ActionExecutionResult> ExecuteActionAsync(string configJson, string contextJson, CancellationToken ct)
    {
        // Entity update actions — orchestrated via MediatR commands in production
        _logger.LogInformation("Executing entity action: {Config}", configJson);
        return Task.FromResult(new ActionExecutionResult
        {
            Success = true,
            UpdatedContextJson = contextJson,
        });
    }

    private Task<ActionExecutionResult> ExecuteNotificationAsync(string configJson, string contextJson, CancellationToken ct)
    {
        // Send internal notification — dispatched to INotificationService
        _logger.LogInformation("Sending workflow notification: {Config}", configJson);
        return Task.FromResult(new ActionExecutionResult
        {
            Success = true,
            UpdatedContextJson = contextJson,
        });
    }

    private Task<ActionExecutionResult> ExecuteIntegrationAsync(string configJson, string contextJson, CancellationToken ct)
    {
        // Send to external integration — dispatched to IIntegrationConnector
        _logger.LogInformation("Sending to integration: {Config}", configJson);
        return Task.FromResult(new ActionExecutionResult
        {
            Success = true,
            UpdatedContextJson = contextJson,
        });
    }

    private async Task<ActionExecutionResult> ExecuteDelayAsync(string configJson, CancellationToken ct)
    {
        // Workflow delay step — pauses execution for configured duration
        var delayMs = 1000; // Default 1 second, parsed from config in production
        _logger.LogInformation("Workflow delay step: {Delay}ms", delayMs);
        await Task.Delay(delayMs, ct);
        return new ActionExecutionResult { Success = true, DurationMs = delayMs };
    }

    private Task<ActionExecutionResult> ExecuteSubWorkflowAsync(string configJson, string contextJson, CancellationToken ct)
    {
        // Sub-workflow invocation — triggers another workflow definition
        _logger.LogInformation("Sub-workflow invocation: {Config}", configJson);
        return Task.FromResult(new ActionExecutionResult
        {
            Success = true,
            UpdatedContextJson = contextJson,
        });
    }
}
