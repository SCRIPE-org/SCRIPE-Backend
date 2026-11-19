using Core.Infrastructure.BackgroundJobs;
using DataTransfer.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.BackgroundJobs;

/// <summary>
/// Processes queued asynchronous Data Exchange import jobs inside their captured actor/tenant context.
/// </summary>
public sealed class DataTransferJobProcessorJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DataTransferJobProcessorJob> _logger;

    public DataTransferJobProcessorJob(
        IServiceProvider serviceProvider,
        ILogger<DataTransferJobProcessorJob> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "datatransfer-job-processor";
    public string CronExpression => "*/1 * * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var orchestrator = scope.ServiceProvider.GetRequiredService<IDataExchangeOrchestrator>();
        var processed = await orchestrator.ProcessPendingJobsAsync(ct);
        if (processed > 0)
        {
            _logger.LogInformation(
                "Processed {Count} queued DataTransfer import job(s).",
                processed
            );
        }
    }
}
