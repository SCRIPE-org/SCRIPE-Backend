using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.BackgroundJobs;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Outbox;

/// <summary>
/// Background processor that polls the outbox table in EACH registered module database
/// for unprocessed messages, routing integration events to <see cref="IEventBus"/> and
/// domain events to the registered <see cref="Application.Events.IDomainEventPublisher"/>.
/// <para>
/// In Single-mode: all modules share one DB, so the processor reads one shared table.
/// In Multi-mode: each module has its own DB with its own outbox table; the processor
/// iterates all registered contexts via <see cref="OutboxContextRegistry"/>.
/// </para>
/// </summary>
public class OutboxProcessorJob : IAutoRegisteredJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly OutboxContextRegistry _registry;
    private readonly IDistributedLock _distributedLock;
    private readonly ILogger<OutboxProcessorJob> _logger;
    private readonly IOutboxEventTypeAllowlist _eventTypeAllowlist;
    private readonly OutboxRetryScheduleTracker? _retryTracker;
    private readonly IDateTimeProvider _clock;
    private const int BatchSize = 50;
    private const int MaxRetries = 5;
    private const int MaxSafeExceptionTypeLength = 128;
    private static readonly TimeSpan DispatchLockLease = TimeSpan.FromMinutes(10);
    private const string DispatchLockKeyPrefix = "job:outbox-processor:dispatch-lock:";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public string JobId => "outbox-processor";
    public string CronExpression => "* * * * *"; // Every minute

    public OutboxProcessorJob(
        IServiceScopeFactory scopeFactory,
        OutboxContextRegistry registry,
        IDistributedLock distributedLock,
        ILogger<OutboxProcessorJob> logger,
        IOutboxEventTypeAllowlist? eventTypeAllowlist = null,
        OutboxRetryScheduleTracker? retryTracker = null,
        IDateTimeProvider? clock = null
    )
    {
        _scopeFactory = scopeFactory;
        _registry = registry;
        _distributedLock = distributedLock;
        _logger = logger;
        _eventTypeAllowlist = eventTypeAllowlist ?? new OutboxEventTypeAllowlist();
        _retryTracker = retryTracker;
        _clock = clock ?? new DateTimeProvider();
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        foreach (var contextType in _registry.ContextTypes)
        {
            try
            {
                await ProcessContextAsync(contextType, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    "[{JobId}] Error processing outbox for context {ContextType} ({ExceptionType})",
                    JobId,
                    contextType.Name,
                    GetSafeExceptionType(ex)
                );
            }
        }
    }

    private async Task ProcessContextAsync(Type contextType, CancellationToken cancellationToken)
    {
        // Per-context lease isolates independent module outboxes while serializing concurrent
        // runs on the same context before opening a scope or querying the database.
        var contextLockKey = $"{DispatchLockKeyPrefix}{contextType.Name}";
        await using var dispatchLock = await _distributedLock.TryAcquireAsync(
            contextLockKey,
            DispatchLockLease,
            cancellationToken
        );
        if (dispatchLock is null)
        {
            _logger.LogInformation(
                "[{JobId}] Another worker owns outbox dispatch lock {LockKey}; skipping {ContextType}.",
                JobId,
                contextLockKey,
                contextType.Name
            );
            return;
        }

        using var _ = RlsElevationScope.BeginAmbient(
            RlsElevationReason.BackgroundJob,
            $"OutboxProcessorJob:{contextType.Name}"
        );
        using var scope = _scopeFactory.CreateScope();
        var dbContext = (BaseDbContext)scope.ServiceProvider.GetRequiredService(contextType);

        var messages = await dbContext
            .OutboxMessages.Where(m => m.ProcessedOn == null && m.RetryCount < MaxRetries)
            .OrderBy(m => m.OccurredOn)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        if (messages.Count == 0)
            return;

        _logger.LogInformation(
            "[{JobId}] Processing {Count} outbox messages from {Context}",
            JobId,
            messages.Count,
            contextType.Name
        );

        var processedCount = 0;
        var failedCount = 0;
        var deferredCount = 0;

        foreach (var message in messages)
        {
            var utcNow = _clock.UtcNow;
            if (_retryTracker is not null && !_retryTracker.IsDue(message.Id, utcNow))
            {
                deferredCount++;
                continue;
            }

            try
            {
                if (!_eventTypeAllowlist.TryResolveAllowedType(message.Type, out var eventType))
                {
                    _logger.LogError(
                        "Cannot resolve or allow event type for outbox message {MessageId}. Marking as dead-letter.",
                        message.Id
                    );
                    message.Error = "DisallowedOrUnknownEventType";
                    message.RetryCount = MaxRetries; // Dead-letter
                    _retryTracker?.Clear(message.Id);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    failedCount++;
                    continue;
                }

                var @event = JsonSerializer.Deserialize(message.Content, eventType, JsonOptions);
                if (@event is null)
                {
                    _logger.LogError(
                        "Outbox message {MessageId} contained a null event payload; marking it as dead-letter.",
                        message.Id
                    );
                    message.Error = "NullOutboxPayload";
                    message.RetryCount = MaxRetries;
                    _retryTracker?.Clear(message.Id);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    failedCount++;
                    continue;
                }

                if (@event is IIntegrationEvent integrationEvent)
                {
                    var eventBus = scope.ServiceProvider.GetRequiredService<IEventBus>();
                    await eventBus.PublishAsync(integrationEvent, cancellationToken);
                }
                else
                {
                    // A failed consumer may leave tracked changes in its DbContext. Give each
                    // delivery a fresh scope so those changes cannot be flushed by a later event
                    // or by the source outbox context's SaveChanges call.
                    using var consumerScope = _scopeFactory.CreateScope();
                    using var consumerElevation = consumerScope
                        .ServiceProvider.GetService<IRlsElevationScope>()
                        ?.Begin(
                            RlsElevationReason.BackgroundJob,
                            $"OutboxConsumer:{eventType.Name}"
                        );
                    var domainEventPublisher =
                        consumerScope.ServiceProvider.GetRequiredService<Application.Events.IDomainEventPublisher>();

                    var publishMethod = typeof(Application.Events.IDomainEventPublisher)
                        .GetMethod(nameof(Application.Events.IDomainEventPublisher.PublishAsync))!
                        .MakeGenericMethod(eventType);

                    var task = (Task)
                        publishMethod.Invoke(domainEventPublisher, [@event, cancellationToken])!;
                    await task;
                }

                message.ProcessedOn = _clock.UtcNow;
                message.Error = null;
                _retryTracker?.Clear(message.Id);
                await dbContext.SaveChangesAsync(cancellationToken);
                processedCount++;

                _logger.LogDebug(
                    "Processed outbox message {MessageId} ({EventType})",
                    message.Id,
                    eventType.Name
                );
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                message.RetryCount++;
                var exceptionType = GetSafeExceptionType(ex);
                message.Error = exceptionType;

                if (message.RetryCount >= MaxRetries)
                {
                    _retryTracker?.Clear(message.Id);
                    _logger.LogError(
                        "Outbox message {MessageId} failed with {ExceptionType}; exceeded max retries ({MaxRetries}). Dead-lettered.",
                        message.Id,
                        exceptionType,
                        MaxRetries
                    );
                }
                else
                {
                    _retryTracker?.RecordFailure(message.Id, message.RetryCount, _clock.UtcNow);
                    _logger.LogWarning(
                        "Outbox message {MessageId} failed with {ExceptionType} (attempt {Attempt}/{MaxRetries}). Will retry.",
                        message.Id,
                        exceptionType,
                        message.RetryCount,
                        MaxRetries
                    );
                }

                await dbContext.SaveChangesAsync(cancellationToken);
                failedCount++;
            }
        }

        _logger.LogInformation(
            "[{JobId}] Outbox batch complete ({Context}): {Processed} published, {Failed} failed/retrying, {Deferred} deferred by backoff",
            JobId,
            contextType.Name,
            processedCount,
            failedCount,
            deferredCount
        );
    }

    private static string GetSafeExceptionType(Exception exception)
    {
        var unwrapped =
            exception is System.Reflection.TargetInvocationException tie && tie.InnerException is not null
                ? tie.InnerException
                : exception;
        var exceptionType = unwrapped.GetType().Name;
        return exceptionType.Length <= MaxSafeExceptionTypeLength
            ? exceptionType
            : exceptionType[..MaxSafeExceptionTypeLength];
    }
}
