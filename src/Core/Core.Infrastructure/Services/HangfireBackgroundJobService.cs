using System.Linq.Expressions;
using Core.Application.Abstractions;
using Hangfire;

namespace Core.Infrastructure.Services;

/// <summary>
/// Hangfire implementation of background job service.
/// Persists jobs to database - survives application restarts.
/// Activated when "BackgroundJobs:UseHangfire" = true in appsettings.json.
/// </summary>
public sealed class HangfireBackgroundJobService : IBackgroundJobService
{
    public string Enqueue<T>(Expression<Func<T, Task>> methodCall)
        where T : class
    {
        return BackgroundJob.Enqueue(methodCall);
    }

    public string Enqueue(Expression<Func<Task>> methodCall)
    {
        return BackgroundJob.Enqueue(methodCall);
    }

    public string Schedule(Expression<Func<Task>> methodCall, TimeSpan delay)
    {
        return BackgroundJob.Schedule(methodCall, delay);
    }

    public void RecurringJob(string jobId, Expression<Func<Task>> methodCall, string cronExpression)
    {
        Hangfire.RecurringJob.AddOrUpdate(jobId, methodCall, cronExpression);
    }
}
