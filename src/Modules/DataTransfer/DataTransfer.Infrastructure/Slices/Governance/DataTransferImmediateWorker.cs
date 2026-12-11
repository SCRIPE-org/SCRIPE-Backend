using System.Collections.Concurrent;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using DataTransfer.Application.Abstractions;
using DataTransfer.Application.Configuration;
using DataTransfer.Infrastructure.Persistence;
using DataTransfer.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DataTransfer.Infrastructure.BackgroundJobs;

/// <summary>
/// Bounded fair multi-worker background executor (<c>MaxConcurrentWorkers</c>) with per-tenant
/// round-robin fairness scheduling and cooperative cancellation registry for queued and actively
/// running Data Exchange and Report jobs.
/// Works hand-in-hand with <see cref="DataTransferJobProcessorJob"/> (1-minute durable recovery sweep).
/// </summary>
public sealed class DataTransferImmediateWorker(
    IServiceProvider serviceProvider,
    ILogger<DataTransferImmediateWorker> logger,
    IOptions<DataTransferOptions>? options = null
) : BackgroundService, IDataTransferJobWakeupSignal, IDataTransferCancellationRegistry
{
    private readonly DataTransferOptions _options = options?.Value ?? new DataTransferOptions();

    private readonly object _queueLock = new();
    private readonly Dictionary<Guid, Queue<Guid>> _tenantQueues = new();
    private readonly Queue<Guid> _tenantRing = new();
    private readonly HashSet<Guid> _tenantsInRing = [];
    private readonly Dictionary<Guid, int> _activePerTenant = new();
    private readonly SemaphoreSlim _workSignal = new(0);

    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _activeTokens = new();

    /// <summary>
    /// Gets the configured maximum concurrent background worker count.
    /// </summary>
    internal int MaxConcurrentWorkers => Math.Clamp(_options.MaxConcurrentWorkers, 1, 64);

    /// <summary>
    /// Gets the configured maximum concurrent background jobs permitted per tenant.
    /// </summary>
    internal int MaxConcurrentWorkersPerTenant =>
        Math.Clamp(_options.MaxConcurrentWorkersPerTenant, 1, MaxConcurrentWorkers);

    /// <inheritdoc />
    public void Signal(Guid jobId) => Signal(jobId, tenantId: null);

    /// <inheritdoc />
    public void Signal(Guid jobId, Guid? tenantId)
    {
        if (jobId == Guid.Empty)
            return;

        var bucket = tenantId ?? Guid.Empty;
        lock (_queueLock)
        {
            if (!_tenantQueues.TryGetValue(bucket, out var queue))
            {
                queue = new Queue<Guid>();
                _tenantQueues[bucket] = queue;
            }

            queue.Enqueue(jobId);
            if (_tenantsInRing.Add(bucket))
            {
                _tenantRing.Enqueue(bucket);
            }
        }

        _workSignal.Release();
    }

    /// <inheritdoc />
    public async ValueTask<Guid> WaitNextAsync(CancellationToken ct)
    {
        while (true)
        {
            await _workSignal.WaitAsync(ct);
            if (TryDequeueFairJob(out var jobId, out _))
            {
                return jobId;
            }
        }
    }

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

    /// <summary>
    /// Attempts to dequeue the next fair job across active tenant queues without allowing
    /// any single tenant to exceed <see cref="MaxConcurrentWorkersPerTenant"/> while other tenants wait.
    /// </summary>
    internal bool TryDequeueFairJob(
        out Guid jobId,
        out Guid tenantBucket,
        bool trackActiveSlot = false
    )
    {
        lock (_queueLock)
        {
            var ringCount = _tenantRing.Count;
            var perTenantLimit = MaxConcurrentWorkersPerTenant;

            for (var i = 0; i < ringCount; i++)
            {
                var candidateBucket = _tenantRing.Dequeue();
                if (!_tenantQueues.TryGetValue(candidateBucket, out var queue) || queue.Count == 0)
                {
                    _tenantsInRing.Remove(candidateBucket);
                    _tenantQueues.Remove(candidateBucket);
                    continue;
                }

                // Untyped fallback bucket (tenantId == null) is not throttled to a single tenant cap
                // because distinct callers without tenant hints share Guid.Empty.
                var activeCount = _activePerTenant.GetValueOrDefault(candidateBucket);
                var underCap = candidateBucket == Guid.Empty || activeCount < perTenantLimit;

                if (!underCap)
                {
                    _tenantRing.Enqueue(candidateBucket);
                    continue;
                }

                jobId = queue.Dequeue();
                tenantBucket = candidateBucket;

                if (queue.Count > 0)
                {
                    _tenantRing.Enqueue(candidateBucket);
                }
                else
                {
                    _tenantsInRing.Remove(candidateBucket);
                    _tenantQueues.Remove(candidateBucket);
                }

                if (trackActiveSlot)
                {
                    _activePerTenant[candidateBucket] = activeCount + 1;
                }

                return true;
            }
        }

        jobId = Guid.Empty;
        tenantBucket = Guid.Empty;
        return false;
    }

    internal void ReleaseTenantSlot(Guid tenantBucket)
    {
        var shouldWake = false;
        lock (_queueLock)
        {
            if (_activePerTenant.TryGetValue(tenantBucket, out var current))
            {
                if (current <= 1)
                    _activePerTenant.Remove(tenantBucket);
                else
                    _activePerTenant[tenantBucket] = current - 1;
            }

            if (_tenantQueues.TryGetValue(tenantBucket, out var queue) && queue.Count > 0)
            {
                if (_tenantsInRing.Add(tenantBucket))
                {
                    _tenantRing.Enqueue(tenantBucket);
                }
                shouldWake = true;
            }
        }

        if (shouldWake)
        {
            _workSignal.Release();
        }
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerCount = MaxConcurrentWorkers;
        var workers = Enumerable
            .Range(0, workerCount)
            .Select(_ => RunWorkerLoopAsync(stoppingToken))
            .ToArray();

        await Task.WhenAll(workers);
    }

    private async Task RunWorkerLoopAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _workSignal.WaitAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            if (!TryDequeueFairJob(out var jobId, out var tenantBucket, trackActiveSlot: true))
            {
                continue;
            }

            try
            {
                await ExecuteSingleJobWithTimeoutAsync(jobId, stoppingToken);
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
            finally
            {
                ReleaseTenantSlot(tenantBucket);
            }
        }
    }

    internal async Task ExecuteSingleJobWithTimeoutAsync(
        Guid jobId,
        CancellationToken stoppingToken
    )
    {
        var timeoutSeconds = Math.Clamp(_options.ExecutionTimeoutSeconds, 10, 86_400);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

        using var scope = serviceProvider.CreateScope();
        using var rlsScope = scope
            .ServiceProvider.GetService<IRlsElevationScope>()
            ?.Begin(RlsElevationReason.BackgroundJob, "DataTransferImmediateWorker.ExecuteAsync")
            ?? RlsElevationScope.BeginAmbient(
                RlsElevationReason.BackgroundJob,
                "DataTransferImmediateWorker.ExecuteAsync"
            );

        var db = scope.ServiceProvider.GetService<DataTransferDbContext>();
        string? importMode = null;
        if (db is not null)
        {
            importMode = await db
                .Jobs.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(j => !j.IsDeleted && j.Id == jobId)
                .Select(j => j.ImportMode)
                .FirstOrDefaultAsync(timeoutCts.Token);
        }

        if (string.Equals(importMode, "Report", StringComparison.OrdinalIgnoreCase))
        {
            var reportRunner = scope.ServiceProvider.GetService<IReportJobRunner>();
            if (reportRunner is not null)
            {
                await reportRunner.ProcessSingleReportJobAsync(jobId, timeoutCts.Token);
                return;
            }
        }

        var orchestrator = scope.ServiceProvider.GetRequiredService<IDataExchangeOrchestrator>();
        await orchestrator.ProcessSingleJobAsync(jobId, timeoutCts.Token);
    }
}
