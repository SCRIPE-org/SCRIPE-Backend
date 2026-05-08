using System.Reflection;
using System.Text.Json;
using Core.Application.Events;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Outbox;

/// <summary>
/// Background processor that polls the outbox table for unprocessed messages
/// and publishes them via <see cref="IEventBus"/>.
/// Designed to be invoked by Hangfire as a recurring job per module context.
/// </summary>
public class OutboxProcessorJob : IAutoRegisteredJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxProcessorJob> _logger;
    private const int BatchSize = 50;
    private const int MaxRetries = 5;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public string JobId => "outbox-processor-core";
    public string CronExpression => "* * * * *"; // Every minute

    public OutboxProcessorJob(IServiceScopeFactory scopeFactory, ILogger<OutboxProcessorJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ICoreDbContext>();
        var eventBus = scope.ServiceProvider.GetRequiredService<IEventBus>();

        var messages = await dbContext
            .OutboxMessages.Where(m => m.ProcessedOn == null && m.RetryCount < MaxRetries)
            .OrderBy(m => m.OccurredOn)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (messages.Count == 0)
            return;

        _logger.LogInformation("[{JobId}] Processing {Count} outbox messages", JobId, messages.Count);

        foreach (var message in messages)
        {
            try
            {
                var eventType = Type.GetType(message.Type);
                if (eventType is null)
                {
                    _logger.LogError(
                        "Cannot resolve type {TypeName} for outbox message {MessageId}. Marking as dead-letter.",
                        message.Type,
                        message.Id
                    );
                    message.Error = $"Type not found: {message.Type}";
                    message.RetryCount = MaxRetries; // Dead-letter
                    continue;
                }

                var @event = JsonSerializer.Deserialize(message.Content, eventType, JsonOptions);
                if (@event is IIntegrationEvent integrationEvent)
                {
                    await eventBus.PublishAsync(integrationEvent, ct);
                }
                else if (@event is not null)
                {
                    // Domain event: publish via the NEXORA domain event publisher.
                    var domainEventPublisher =
                        scope.ServiceProvider.GetRequiredService<Application.Events.IDomainEventPublisher>();

                    // Use reflection to call PublishAsync<TEvent>
                    var publishMethod = typeof(Application.Events.IDomainEventPublisher)
                        .GetMethod(nameof(Application.Events.IDomainEventPublisher.PublishAsync))!
                        .MakeGenericMethod(eventType);

                    var task = (Task)publishMethod.Invoke(domainEventPublisher, [@event, ct])!;
                    await task;
                }

                message.ProcessedOn = DateTime.UtcNow;
                message.Error = null;

                _logger.LogDebug(
                    "Processed outbox message {MessageId} ({EventType})",
                    message.Id,
                    message.Type
                );
            }
            catch (Exception ex)
            {
                message.RetryCount++;
                message.Error = $"{ex.GetType().Name}: {ex.Message}";

                if (message.RetryCount >= MaxRetries)
                {
                    _logger.LogError(
                        ex,
                        "Outbox message {MessageId} ({EventType}) exceeded max retries ({MaxRetries}). Dead-lettered.",
                        message.Id,
                        message.Type,
                        MaxRetries
                    );
                }
                else
                {
                    _logger.LogWarning(
                        ex,
                        "Outbox message {MessageId} ({EventType}) failed (attempt {Attempt}/{MaxRetries}). Will retry.",
                        message.Id,
                        message.Type,
                        message.RetryCount,
                        MaxRetries
                    );
                }
            }
        }

        await dbContext.SaveChangesAsync(ct);

        var processed = messages.Count(m => m.ProcessedOn != null);
        var failed = messages.Count(m => m.ProcessedOn == null);
        _logger.LogInformation(
            "[{JobId}] Outbox batch complete: {Processed} published, {Failed} failed/retrying",
            JobId,
            processed,
            failed
        );
    }
}
