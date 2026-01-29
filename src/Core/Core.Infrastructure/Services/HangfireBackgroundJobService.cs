using System.Linq.Expressions;
using Core.Application.Abstractions;
using Hangfire;

namespace Core.Infrastructure.Services;

/// <summary>
/// Hangfire implementation of background job service.
/// Persists jobs to database - survives application restarts.
/// </summary>
public sealed class HangfireBackgroundJobService : IBackgroundJobService
{
    public string Enqueue<T>(Func<T, Task> methodCall) where T : class
    {
        // Hangfire requires Expression for serialization
        throw new NotSupportedException("Use Enqueue(Func<Task>) with static methods or inject service via DI");
    }

    public string Enqueue(Func<Task> methodCall)
    {
        return BackgroundJob.Enqueue(() => methodCall());
    }

    public string Schedule(Func<Task> methodCall, TimeSpan delay)
    {
        return BackgroundJob.Schedule(() => methodCall(), delay);
    }

    public void RecurringJob(string jobId, Func<Task> methodCall, string cronExpression)
    {
        Hangfire.RecurringJob.AddOrUpdate(jobId, () => methodCall(), cronExpression);
    }
}
