using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Outbox;

/// <summary>
/// Recurring cleanup job that removes processed outbox messages older than the retention period.
/// Keeps the outbox table lean for efficient polling.
/// </summary>
public class OutboxCleanupJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxCleanupJob> _logger;
    private const int RetentionDays = 7;

    public OutboxCleanupJob(IServiceScopeFactory scopeFactory, ILogger<OutboxCleanupJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    /// <summary>
    /// Delete processed outbox and inbox messages older than retention period.
    /// Called by Hangfire as a daily recurring job.
    /// </summary>
    public async Task CleanupAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();

        var cutoff = DateTime.UtcNow.AddDays(-RetentionDays);

        // Clean outbox
        var outboxDeleted = await dbContext
            .OutboxMessages.Where(m => m.ProcessedOn != null && m.ProcessedOn < cutoff)
            .ExecuteDeleteAsync(ct);

        // Clean inbox
        var inboxDeleted = await dbContext
            .InboxMessages.Where(m => m.ProcessedOn < cutoff)
            .ExecuteDeleteAsync(ct);

        if (outboxDeleted > 0 || inboxDeleted > 0)
        {
            _logger.LogInformation(
                "Outbox cleanup: deleted {OutboxCount} outbox + {InboxCount} inbox messages older than {Days} days",
                outboxDeleted,
                inboxDeleted,
                RetentionDays
            );
        }
    }
}
