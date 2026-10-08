namespace Core.Application.Sagas;

/// <summary>
/// Defines a saga â€” a sequence of steps that must all succeed or all be compensated.
/// <para>
/// Each step has an Execute action and a Compensate action (undo).
/// If step N fails, steps N-1 â†’ 0 are compensated in reverse order.
/// </para>
/// <example>
/// <code>
/// var saga = new OrderSaga(orderId);
/// saga.AddStep("Reserve Inventory", ReserveStock, ReleaseStock);
/// saga.AddStep("Charge Payment", ChargeCard, RefundCard);
/// saga.AddStep("Send Confirmation", SendEmail, _ => Task.CompletedTask);
///
/// var result = await orchestrator.ExecuteAsync(saga);
/// </code>
/// </example>
/// </summary>
/// <typeparam name="TState">Shared state passed between all saga steps</typeparam>
/// <summary>
/// Represents the ISaga type.
/// </summary>
public interface ISaga<TState>
    where TState : class
{
    /// <summary>
    /// Human-readable name for logging and tracking
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Shared mutable state available to all steps
    /// </summary>
    TState State { get; }

    /// <summary>
    /// Ordered list of steps to execute
    /// </summary>
    IReadOnlyList<SagaStep<TState>> Steps { get; }
}

/// <summary>
/// A single step in a saga with execute and compensate actions
/// </summary>
public record SagaStep<TState>(
    string Name,
    Func<TState, CancellationToken, Task> Execute,
    Func<TState, CancellationToken, Task> Compensate
)
    where TState : class;

/// <summary>
/// Result of a saga execution
/// </summary>
public class SagaResult<TState>
    where TState : class
{
    public bool IsSuccess { get; init; }
    public TState State { get; init; } = null!;
    public string? FailedStepName { get; init; }
    public Exception? Error { get; init; }
    public IReadOnlyList<string> CompensatedSteps { get; init; } = [];
    public IReadOnlyList<string> CompletedSteps { get; init; } = [];

    public static SagaResult<TState> Success(TState state, IReadOnlyList<string> completedSteps) =>
        new()
        {
            IsSuccess = true,
            State = state,
            CompletedSteps = completedSteps,
        };

    public static SagaResult<TState> Failure(
        TState state,
        string failedStep,
        Exception error,
        IReadOnlyList<string> completedSteps,
        IReadOnlyList<string> compensatedSteps
    ) =>
        new()
        {
            IsSuccess = false,
            State = state,
            FailedStepName = failedStep,
            Error = error,
            CompletedSteps = completedSteps,
            CompensatedSteps = compensatedSteps,
        };
}

/// <summary>
/// Base class for building sagas with a fluent API
/// </summary>
public abstract class SagaBase<TState> : ISaga<TState>
    where TState : class
{
    private readonly List<SagaStep<TState>> _steps = [];

    public abstract string Name { get; }
    public TState State { get; }
    public IReadOnlyList<SagaStep<TState>> Steps => _steps.AsReadOnly();

    protected SagaBase(TState state)
    {
        State = state;
    }

    /// <summary>
    /// Add a step to the saga
    /// </summary>
    protected void AddStep(
        string name,
        Func<TState, CancellationToken, Task> execute,
        Func<TState, CancellationToken, Task> compensate
    )
    {
        _steps.Add(new SagaStep<TState>(name, execute, compensate));
    }

    /// <summary>
    /// Add a step with no compensation needed (fire-and-forget step)
    /// </summary>
    protected void AddStep(string name, Func<TState, CancellationToken, Task> execute)
    {
        _steps.Add(new SagaStep<TState>(name, execute, (_, _) => Task.CompletedTask));
    }
}
