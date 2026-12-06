using System.Collections.Concurrent;
using System.Threading.Channels;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using DataTransfer.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DataTransfer.Infrastructure.BackgroundJobs;

/// <summary>
/// Event-driven <see cref="Channel{T}"/> background worker (<c>&lt; 50ms</c> dispatch latency)
/// plus cooperative cancellation registry for queued and actively running Data Exchange jobs.
/// Works hand-in-hand with <see cref="DataTransferJobProcessorJob"/> (1-minute durable recovery sweep).
/// </summary>
public sealed class DataTransferImmediateWorker(
    IServiceProvider serviceProvider,
    ILogger<DataTransferImmediateWorker> logger
) : BackgroundService, IDataTransferJobWakeupSignal, IDataTransferCancellationRegistry
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false,
        }
    );

    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _activeTokens = new();

    /// <inheritdoc />
    public void Signal(Guid jobId)
    {
        if (jobId != Guid.Empty)
        {
            _channel.Writer.TryWrite(jobId);
        }
    }

    /// <inheritdoc />
    public ValueTask<Guid> WaitNextAsync(CancellationToken ct) => _channel.Reader.ReadAsync(ct);

    /// <inheritdoc />
    public CancellationToken RegisterJob(Guid jobId, CancellationToken hostToken)
    {
        var linked = CancellationTokenSource.CreateLinkedTokenSource(hostToken);
        if (_activeTokens.TryRemove(jobId, out var previous))
        {
            previous.Dispose();
        }

        _activeTokens[jobId] = linked;
        return linked.Token;
    }

    /// <inheritdoc />
    public bool RequestCancel(Guid jobId)
    {
        if (_activeTokens.TryGetValue(jobId, out var cts))
        {
            try
            {
                cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Already finished and disposed concurrently
            }

            return true;
        }

        return false;
    }

    /// <inheritdoc />
    public void UnregisterJob(Guid jobId)
    {
        if (_activeTokens.TryRemove(jobId, out var cts))
        {
            cts.Dispose();
        }
    }

    /// <inheritdoc />
    public bool IsJobActive(Guid jobId) => _activeTokens.ContainsKey(jobId);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var jobId in _channel.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = serviceProvider.CreateScope();
                using var rlsScope =
                    scope.ServiceProvider.GetService<IRlsElevationScope>()?.Begin(
                        RlsElevationReason.BackgroundJob,
                        "DataTransferImmediateWorker.ExecuteAsync"
                    )
                    ?? RlsElevationScope.BeginAmbient(
                        RlsElevationReason.BackgroundJob,
                        "DataTransferImmediateWorker.ExecuteAsync"
                    );
                var orchestrator =
                    scope.ServiceProvider.GetRequiredService<IDataExchangeOrchestrator>();
                await orchestrator.ProcessSingleJobAsync(jobId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Immediate background processing failed for DataTransfer job {JobId}.",
                    jobId
                );
            }
        }
    }
}
