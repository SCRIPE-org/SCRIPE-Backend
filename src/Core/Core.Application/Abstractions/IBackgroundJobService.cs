namespace Core.Application.Abstractions;

/// <summary>
/// Abstraction for background job scheduling.
/// Allows swapping implementations (Hangfire, in-memory, etc.)
/// </summary>
public interface IBackgroundJobService
{
    /// <summary>
    /// Enqueue a job for immediate background execution.
    /// </summary>
    string Enqueue<T>(Func<T, Task> methodCall) where T : class;

    /// <summary>
    /// Enqueue a job with specific arguments.
    /// </summary>
    string Enqueue(Func<Task> methodCall);

    /// <summary>
    /// Schedule a job to run after a delay.
    /// </summary>
    string Schedule(Func<Task> methodCall, TimeSpan delay);

    /// <summary>
    /// Schedule a recurring job.
    /// </summary>
    void RecurringJob(string jobId, Func<Task> methodCall, string cronExpression);
}
