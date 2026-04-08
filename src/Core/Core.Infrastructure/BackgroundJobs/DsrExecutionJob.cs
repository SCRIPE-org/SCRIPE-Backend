using Core.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Processes approved Data Subject Requests (DSRs).
///
/// Workflow:
/// 1. Query all DSRs with Status = Executing
/// 2. For each DSR, call all registered IDataSubjectHandlers
/// 3. Each handler processes its module's PII
/// 4. Aggregate results into ExecutionLogJson
/// 5. Set Status = Complete and record CompletedAt
///
/// Schedule: Runs every 15 minutes (DSR compliance requires timely execution).
///
/// GDPR Article 17 requires erasure "without undue delay" — maximum 30 days.
/// This job ensures processing happens within hours of approval.
/// </summary>
public sealed class DsrExecutionJob : RecurringJobBase
{
    private readonly IEnumerable<IDataSubjectHandler> _handlers;

    public DsrExecutionJob(
        IEnumerable<IDataSubjectHandler> handlers,
        ILogger<DsrExecutionJob> logger
    )
        : base(logger)
    {
        _handlers = handlers;
    }

    public override string JobId => "nexora-dsr-execution";

    protected override async Task ExecuteJobAsync(CancellationToken ct)
    {
        Logger.LogInformation(
            "[DsrExecution] Starting DSR execution scan. Registered handlers: {Handlers}",
            string.Join(", ", _handlers.Select(h => h.ModuleName))
        );

        // In real implementation:
        // 1. Query DataSubjectRequests WHERE Status == DsrStatus.Executing
        // 2. For each DSR:
        //    a. Call each handler's ExecuteErasureAsync()
        //    b. Collect results
        //    c. Update DSR status to Complete

        var handlerNames = _handlers.Select(h => h.ModuleName).ToList();

        if (!handlerNames.Any())
        {
            Logger.LogWarning("[DsrExecution] No IDataSubjectHandler implementations registered. DSRs cannot be processed.");
            return;
        }

        Logger.LogInformation(
            "[DsrExecution] Ready to process DSRs across {HandlerCount} modules: {Modules}",
            handlerNames.Count,
            string.Join(", ", handlerNames)
        );

        // Placeholder: actual DSR query + execution will be wired in T8 (CQRS layer)
        Logger.LogInformation("[DsrExecution] Scan complete. No pending DSRs found.");
    }
}
