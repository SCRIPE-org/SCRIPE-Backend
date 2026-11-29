using Core.Application.Idempotency;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Decoupled background purge job discovering all registered <see cref="IIdempotencyReceiptPurger"/>
/// module providers via Inversion of Control. Enforces configurable retention (default 30 days)
/// without Core referencing module DbContexts.
/// </summary>
public sealed class IdempotencyReceiptPurgeJob : IAutoRegisteredJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<IdempotencyOptions>? _options;
    private readonly ILogger<IdempotencyReceiptPurgeJob> _logger;

    public string JobId => "idempotency-receipt-purge";
    public string CronExpression => "0 3 * * *";

    public IdempotencyReceiptPurgeJob(
        IServiceScopeFactory scopeFactory,
        ILogger<IdempotencyReceiptPurgeJob> logger,
        IOptions<IdempotencyOptions>? options = null
    )
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _options = options;
    }

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var purgers = scope.ServiceProvider.GetServices<IIdempotencyReceiptPurger>().ToList();
        var retentionDays = _options?.Value?.DurableRetentionDays ?? 30;
        var cutoffUtc = DateTime.UtcNow.AddDays(-retentionDays);

        if (purgers.Count == 0)
        {
            _logger.LogInformation(
                "[{JobId}] No module IIdempotencyReceiptPurger providers registered. Purge skipped.",
                JobId
            );
            return;
        }

        var totalPurged = 0;
        foreach (var purger in purgers)
        {
            try
            {
                var purged = await purger.PurgeExpiredReceiptsAsync(cutoffUtc, ct);
                totalPurged += purged;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "[{JobId}] Error purging idempotency receipts for module {Module}.",
                    JobId,
                    purger.ModuleName
                );
            }
        }

        _logger.LogInformation(
            "[{JobId}] Completed purge across {ModuleCount} modules. Total receipts purged: {TotalPurged} (older than {Days} days).",
            JobId,
            purgers.Count,
            totalPurged,
            retentionDays
        );
    }
}
