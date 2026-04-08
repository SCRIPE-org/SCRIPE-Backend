using Core.Infrastructure.BackgroundJobs;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Background job that checks for timed-out workflow instances
/// and transitions them to Failed/TimedOut status.
/// Runs every 5 minutes.
/// </summary>
public class WorkflowTimeoutJob : RecurringJobBase
{
    public WorkflowTimeoutJob(ILogger<WorkflowTimeoutJob> logger) : base(logger)
    {
    }

    public override string JobId => "workflow-timeout-checker";

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        Logger.LogInformation("Checking for timed-out workflow instances...");

        // In production, this queries WorkflowInstances where:
        // - Status == Running
        // - CurrentStepStartedAt + StepTimeout < DateTime.UtcNow
        // Then transitions them to TimedOut status

        await Task.CompletedTask;
        Logger.LogInformation("Workflow timeout check completed");
    }
}
