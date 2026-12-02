using System.Linq.Expressions;

namespace Core.Application.Abstractions;

/// <summary>
/// Abstraction for background job scheduling.
/// Allows swapping implementations (Hangfire, in-memory, etc.)
/// controlled by appsettings.json "BackgroundJobs" config section.
/// </summary>
public interface IBackgroundJobService
{
    /// <summary>
    /// Enqueue a fire-and-forget job that resolves service T from DI at execution time.
    /// Hangfire: serialized to Expression — service is resolved from container when dequeued.
    /// Native: resolved from IServiceProvider immediately, executed on background thread.
    /// </summary>
    string Enqueue<T>(Expression<Func<T, Task>> methodCall)
        where T : class;

    /// <summary>
    /// Enqueue a job with specific arguments (closure-based).
    /// </summary>
    string Enqueue(Expression<Func<Task>> methodCall);

    /// <summary>
    /// Schedule a job to run after a delay.
    /// </summary>
    string Schedule(Expression<Func<Task>> methodCall, TimeSpan delay);

    /// <summary>
    /// Schedule a recurring job.
    /// </summary>
    void RecurringJob(string jobId, Expression<Func<Task>> methodCall, string cronExpression);
}
