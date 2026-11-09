using Core.Infrastructure.Database;
using Core.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.BackgroundJobs;

/// <summary>
/// Recurring job that removes processed outbox/inbox messages older than retention period.
/// Iterates all registered module databases via <see cref="OutboxContextRegistry"/>.
/// </summary>
public partial class OutboxCleanupJob : IAutoRegisteredJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OutboxContextRegistry _registry;
    private readonly ILogger<OutboxCleanupJob> _logger;
    private const int RetentionDays = 7;

    public string JobId => "outbox-cleanup";
    public string CronExpression => "0 5 * * *";

    public OutboxCleanupJob(
        IServiceScopeFactory scopeFactory,
        OutboxContextRegistry registry,
        ILogger<OutboxCleanupJob> logger
    )
    {
        _scopeFactory = scopeFactory;
        _registry = registry;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        foreach (var contextType in _registry.ContextTypes)
        {
            try
            {
                await CleanContextAsync(contextType, ct);
            }
            catch (Exception ex)
            {
                LogCleanError(_logger, ex, JobId, contextType.Name);
            }
        }
    }

    private async Task CleanContextAsync(Type contextType, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = (BaseDbContext)scope.ServiceProvider.GetRequiredService(contextType);
        var cutoff = DateTime.UtcNow.AddDays(-RetentionDays);

        int outboxDeleted = 0;
        var outboxIds = await dbContext
            .OutboxMessages.Where(m => m.ProcessedOn != null && m.ProcessedOn < cutoff)
            .Select(m => m.Id)
            .ToListAsync(ct);

        foreach (var chunk in outboxIds.Chunk(1000))
        {
            var entities = chunk.Select(id => new OutboxMessage { Id = id }).ToList();
            dbContext.OutboxMessages.AttachRange(entities);
            dbContext.OutboxMessages.RemoveRange(entities);
            outboxDeleted += await dbContext.SaveChangesAsync(ct);
            dbContext.ChangeTracker.Clear();
        }

        int inboxDeleted = 0;
        var inboxKeys = await dbContext
            .InboxMessages.Where(m => m.ProcessedOn < cutoff)
            .Select(m => new { m.EventId, m.HandlerName })
            .ToListAsync(ct);

        foreach (var chunk in inboxKeys.Chunk(1000))
        {
            var entities = chunk
                .Select(k => new InboxMessage { EventId = k.EventId, HandlerName = k.HandlerName })
                .ToList();
            dbContext.InboxMessages.AttachRange(entities);
            dbContext.InboxMessages.RemoveRange(entities);
            inboxDeleted += await dbContext.SaveChangesAsync(ct);
            dbContext.ChangeTracker.Clear();
        }

        if (outboxDeleted > 0 || inboxDeleted > 0)
        {
            LogCleanComplete(
                _logger,
                JobId,
                outboxDeleted,
                inboxDeleted,
                RetentionDays,
                contextType.Name
            );
        }
    }

    #region LoggerMessages

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "[{JobId}] Error cleaning outbox for context {ContextType}"
    )]
    private static partial void LogCleanError(
        ILogger logger,
        Exception ex,
        string jobId,
        string contextType
    );

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "[{JobId}] Deleted {Outbox} outbox + {Inbox} inbox messages older than {Days} days from {Context}"
    )]
    private static partial void LogCleanComplete(
        ILogger logger,
        string jobId,
        int outbox,
        int inbox,
        int days,
        string context
    );

    #endregion
}
