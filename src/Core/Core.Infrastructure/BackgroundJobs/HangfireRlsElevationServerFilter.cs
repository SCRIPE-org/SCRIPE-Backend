using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Hangfire.Server;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Hangfire server filter that establishes a scoped <see cref="RlsElevationReason.BackgroundJob"/>
/// frame for every Hangfire worker execution (which runs without an HTTP request context) and
/// guarantees restoration when the job finishes or faults.
/// </summary>
public sealed class HangfireRlsElevationServerFilter : IServerFilter
{
    private const string ScopeItemKey = "Scripe.RlsElevationScope";

    /// <inheritdoc />
    public void OnPerforming(PerformingContext filterContext)
    {
        var jobName = filterContext.BackgroundJob?.Job?.Type?.Name ?? "UnknownJob";
        var methodName = filterContext.BackgroundJob?.Job?.Method?.Name ?? "Execute";
        var handle = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            $"Hangfire:{jobName}.{methodName}"
        );
        filterContext.Items[ScopeItemKey] = handle;
    }

    /// <inheritdoc />
    public void OnPerformed(PerformedContext filterContext)
    {
        if (
            filterContext.Items.TryGetValue(ScopeItemKey, out var value)
            && value is IDisposable handle
        )
        {
            handle.Dispose();
            filterContext.Items.Remove(ScopeItemKey);
        }
    }
}
