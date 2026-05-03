using Core.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Recurring job that removes processed outbox/inbox messages older than retention period.
/// </summary>
public class OutboxCleanupJob : IAutoRegisteredJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxCleanupJob> _logger;
    private const int RetentionDays = 7;

    public string JobId => "core-outbox-cleanup";
    public string CronExpression => "0 5 * * *";

    public OutboxCleanupJob(IServiceScopeFactory scopeFactory, ILogger<OutboxCleanupJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<OutboxDbContext>();
        var cutoff = DateTime.UtcNow.AddDays(-RetentionDays);

        var outboxDeleted = await dbContext
            .OutboxMessages.Where(m => m.ProcessedOn != null && m.ProcessedOn < cutoff)
            .ExecuteDeleteAsync(ct);

        var inboxDeleted = await dbContext
            .InboxMessages.Where(m => m.ProcessedOn < cutoff)
            .ExecuteDeleteAsync(ct);

        if (outboxDeleted > 0 || inboxDeleted > 0)
        {
            _logger.LogInformation(
                "[{JobId}] Deleted {Outbox} outbox + {Inbox} inbox messages older than {Days} days",
                JobId,
                outboxDeleted,
                inboxDeleted,
                RetentionDays
            );
        }
    }
}
