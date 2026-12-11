using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using DataTransfer.Application.Abstractions;
using DataTransfer.Infrastructure.Services;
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
        var rlsElevation = scope.ServiceProvider.GetService<IRlsElevationScope>();
        using var rlsScope = rlsElevation?.Begin(
            RlsElevationReason.BackgroundJob,
            "DataTransferJobProcessorJob.Execute"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "DataTransferJobProcessorJob.Execute"
            );
        var orchestrator = scope.ServiceProvider.GetRequiredService<IDataExchangeOrchestrator>();
        var processed = await orchestrator.ProcessPendingJobsAsync(ct);

        var reportRunner = scope.ServiceProvider.GetService<IReportJobRunner>();
        if (reportRunner is not null)
        {
            processed += await reportRunner.ProcessPendingReportJobsAsync(ct);
        }

        if (processed > 0)
        {
            _logger.LogInformation(
                "Processed {Count} queued DataTransfer import/report job(s).",
                processed
            );
        }
    }
}
