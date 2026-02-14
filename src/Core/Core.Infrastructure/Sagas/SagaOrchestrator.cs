using Core.Application.Sagas;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Sagas;

/// <summary>
/// Orchestrates saga execution: runs steps sequentially, compensates on failure.
/// <para>
/// On success: all steps execute in order.
/// On failure at step N: compensates steps N-1 → 0 in reverse order.
/// Returns <see cref="SagaResult{TState}"/> with full execution trace.
/// </para>
/// </summary>
public class SagaOrchestrator
{
    private readonly ILogger<SagaOrchestrator> _logger;

    public SagaOrchestrator(ILogger<SagaOrchestrator> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Execute a saga with automatic compensation on failure
    /// </summary>
    public async Task<SagaResult<TState>> ExecuteAsync<TState>(
        ISaga<TState> saga,
        CancellationToken ct = default
    )
        where TState : class
    {
        var completedSteps = new List<string>();

        _logger.LogInformation(
            "Starting saga '{SagaName}' with {StepCount} steps",
            saga.Name,
            saga.Steps.Count
        );

        for (var i = 0; i < saga.Steps.Count; i++)
        {
            var step = saga.Steps[i];

            try
            {
                _logger.LogDebug(
                    "Saga '{SagaName}' — executing step {StepIndex}/{StepCount}: '{StepName}'",
                    saga.Name,
                    i + 1,
                    saga.Steps.Count,
                    step.Name
                );

                await step.Execute(saga.State, ct);
                completedSteps.Add(step.Name);

                _logger.LogDebug(
                    "Saga '{SagaName}' — step '{StepName}' completed successfully",
                    saga.Name,
                    step.Name
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Saga '{SagaName}' — step '{StepName}' FAILED. Compensating {CompensateCount} completed steps.",
                    saga.Name,
                    step.Name,
                    completedSteps.Count
                );

                var compensatedSteps = await CompensateAsync(saga, completedSteps, ct);

                return SagaResult<TState>.Failure(
                    saga.State,
                    step.Name,
                    ex,
                    completedSteps.AsReadOnly(),
                    compensatedSteps
                );
            }
        }

        _logger.LogInformation(
            "Saga '{SagaName}' completed successfully ({StepCount} steps)",
            saga.Name,
            completedSteps.Count
        );

        return SagaResult<TState>.Success(saga.State, completedSteps.AsReadOnly());
    }

    /// <summary>
    /// Compensate completed steps in reverse order
    /// </summary>
    private async Task<IReadOnlyList<string>> CompensateAsync<TState>(
        ISaga<TState> saga,
        List<string> completedSteps,
        CancellationToken ct
    )
        where TState : class
    {
        var compensatedSteps = new List<string>();

        // Compensate in reverse order
        for (var i = completedSteps.Count - 1; i >= 0; i--)
        {
            var stepName = completedSteps[i];
            var step = saga.Steps.First(s => s.Name == stepName);

            try
            {
                _logger.LogDebug(
                    "Saga '{SagaName}' — compensating step '{StepName}'",
                    saga.Name,
                    stepName
                );

                await step.Compensate(saga.State, ct);
                compensatedSteps.Add(stepName);

                _logger.LogDebug(
                    "Saga '{SagaName}' — step '{StepName}' compensated successfully",
                    saga.Name,
                    stepName
                );
            }
            catch (Exception ex)
            {
                // Compensation failure is critical — log but continue compensating remaining steps
                _logger.LogCritical(
                    ex,
                    "Saga '{SagaName}' — COMPENSATION FAILED for step '{StepName}'. "
                        + "Manual intervention required!",
                    saga.Name,
                    stepName
                );
            }
        }

        _logger.LogInformation(
            "Saga '{SagaName}' — compensated {Count}/{Total} steps",
            saga.Name,
            compensatedSteps.Count,
            completedSteps.Count
        );

        return compensatedSteps.AsReadOnly();
    }
}
