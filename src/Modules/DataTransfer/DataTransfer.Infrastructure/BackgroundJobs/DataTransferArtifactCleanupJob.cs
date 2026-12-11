using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.RowLevelSecurity;
using DataTransfer.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.BackgroundJobs;

/// <summary>
/// Cleans up expired 24-hour job artifacts and abandoned inspect staging blobs (default 2-hour retention) from blob storage.
/// </summary>
public sealed class DataTransferArtifactCleanupJob : IAutoRegisteredJob
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<DataTransferArtifactCleanupJob> _logger;

    public DataTransferArtifactCleanupJob(
        IServiceProvider serviceProvider,
        ILogger<DataTransferArtifactCleanupJob> logger
    )
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public string JobId => "datatransfer-artifact-cleanup";
    public string CronExpression => "0 * * * *";

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var rlsElevation = scope.ServiceProvider.GetService<IRlsElevationScope>();
        using var rlsScope = rlsElevation?.Begin(
            RlsElevationReason.BackgroundJob,
            "DataTransferArtifactCleanupJob.Execute"
        )
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "DataTransferArtifactCleanupJob.Execute"
            );
        var orchestrator = scope.ServiceProvider.GetRequiredService<IDataExchangeOrchestrator>();
        var cleaned = await orchestrator.CleanupExpiredArtifactsAsync(ct);
        if (cleaned > 0)
        {
            _logger.LogInformation(
                "Cleaned up {Count} expired DataTransfer job artifact(s).",
                cleaned
            );
        }
    }
}
