using Core.Application.Abstractions;
using Core.Application.Events;
using Core.Infrastructure.Database;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Oracle.ManagedDataAccess.Client;

namespace Core.Infrastructure.Outbox;

/// <summary>
/// <see cref="IInboxReceiptStore"/> backed by a module's <see cref="BaseDbContext"/>
/// (<c>InboxMessages</c> composite key <c>(EventId, HandlerName)</c>).
/// </summary>
public sealed class BaseDbContextInboxReceiptStore : IInboxReceiptStore
{
    private readonly BaseDbContext _dbContext;

    /// <summary>
    /// Initializes an inbox store bound to <paramref name="dbContext"/>.
    /// </summary>
    public BaseDbContextInboxReceiptStore(BaseDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    /// <inheritdoc />
    public Task<bool> HasProcessedAsync(
        Guid eventId,
        string handlerName,
        CancellationToken ct = default
    ) =>
        _dbContext
            .InboxMessages.AsNoTracking()
            .AnyAsync(m => m.EventId == eventId && m.HandlerName == handlerName, ct);

    /// <inheritdoc />
    public async Task<bool> TryRecordProcessedAsync(
        Guid eventId,
        string handlerName,
        DateTime processedOnUtc,
        CancellationToken ct = default
    )
    {
        var receipt = new InboxMessage
        {
            EventId = eventId,
            HandlerName = handlerName,
            ProcessedOn = processedOnUtc,
        };
        _dbContext.InboxMessages.Add(receipt);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception ex) when (InboxIdempotencyGuard.IsInboxUniqueConstraintViolation(ex, _dbContext))
        {
            _dbContext.Entry(receipt).State = EntityState.Detached;
            return false;
        }
    }
}

/// <summary>
/// Ensures idempotent event consumption keyed by <c>(EventId, HandlerName)</c> so each distinct
/// subscriber executes cleanly once while preserving multi-subscriber fan-out.
/// </summary>
public sealed partial class InboxIdempotencyGuard : IInboxIdempotencyGuard
{
    private const int MaxHandlerNameLength = 500;
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<InboxIdempotencyGuard> _logger;

    /// <summary>
    /// Initializes an <see cref="InboxIdempotencyGuard"/> instance.
    /// </summary>
    public InboxIdempotencyGuard(
        IDateTimeProvider? clock = null,
        ILogger<InboxIdempotencyGuard>? logger = null
    )
    {
        _clock = clock ?? new DateTimeProvider();
        _logger = logger ?? NullLogger<InboxIdempotencyGuard>.Instance;
    }

    /// <inheritdoc />
    public async Task<InboxExecutionOutcome> TryExecuteAsync(
        Guid eventId,
        string handlerName,
        IInboxReceiptStore store,
        Func<CancellationToken, Task> handler,
        CancellationToken ct = default
    )
    {
        ValidateInputs(eventId, handlerName, handler);
        ArgumentNullException.ThrowIfNull(store);

        if (await store.HasProcessedAsync(eventId, handlerName, ct))
        {
            LogDuplicateSkipped(_logger, eventId, handlerName);
            return InboxExecutionOutcome.SkippedDuplicate;
        }

        await handler(ct);

        var recorded = await store.TryRecordProcessedAsync(
            eventId,
            handlerName,
            _clock.UtcNow,
            ct
        );
        if (!recorded)
        {
            LogDuplicateRaceSuppressed(_logger, eventId, handlerName);
            return InboxExecutionOutcome.SkippedDuplicate;
        }

        return InboxExecutionOutcome.Processed;
    }

    /// <summary>
    /// Executes <paramref name="handler"/> inside a database transaction (when relational) together with
    /// inserting the <c>(EventId, HandlerName)</c> receipt into <paramref name="dbContext"/>.
    /// </summary>
    public async Task<InboxExecutionOutcome> TryExecuteAsync(
        BaseDbContext dbContext,
        Guid eventId,
        string handlerName,
        Func<CancellationToken, Task> handler,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ValidateInputs(eventId, handlerName, handler);

        if (
            await dbContext
                .InboxMessages.AsNoTracking()
                .AnyAsync(m => m.EventId == eventId && m.HandlerName == handlerName, ct)
        )
        {
            LogDuplicateSkipped(_logger, eventId, handlerName);
            return InboxExecutionOutcome.SkippedDuplicate;
        }

        if (dbContext.Database.IsRelational() && dbContext.Database.CurrentTransaction is null)
        {
            var strategy = dbContext.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

                if (
                    await dbContext
                        .InboxMessages.AsNoTracking()
                        .AnyAsync(
                            m => m.EventId == eventId && m.HandlerName == handlerName,
                            ct
                        )
                )
                {
                    LogDuplicateSkipped(_logger, eventId, handlerName);
                    return InboxExecutionOutcome.SkippedDuplicate;
                }

                await handler(ct);

                dbContext.InboxMessages.Add(
                    new InboxMessage
                    {
                        EventId = eventId,
                        HandlerName = handlerName,
                        ProcessedOn = _clock.UtcNow,
                    }
                );

                try
                {
                    await dbContext.SaveChangesAsync(ct);
                    await transaction.CommitAsync(ct);
                    return InboxExecutionOutcome.Processed;
                }
                catch (Exception ex) when (IsInboxUniqueConstraintViolation(ex, dbContext))
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    dbContext.ChangeTracker.Clear();
                    LogDuplicateRaceSuppressed(_logger, eventId, handlerName);
                    return InboxExecutionOutcome.SkippedDuplicate;
                }
            });
        }

        await handler(ct);

        var receipt = new InboxMessage
        {
            EventId = eventId,
            HandlerName = handlerName,
            ProcessedOn = _clock.UtcNow,
        };
        dbContext.InboxMessages.Add(receipt);

        try
        {
            await dbContext.SaveChangesAsync(ct);
            return InboxExecutionOutcome.Processed;
        }
        catch (Exception ex) when (IsInboxUniqueConstraintViolation(ex, dbContext))
        {
            if (dbContext.Database.CurrentTransaction is not null)
            {
                // Preserve caller-owned tracked changes inside an ambient transaction; detach only the failed receipt.
                dbContext.Entry(receipt).State = EntityState.Detached;
            }
            else
            {
                dbContext.ChangeTracker.Clear();
            }

            LogDuplicateRaceSuppressed(_logger, eventId, handlerName);
            return InboxExecutionOutcome.SkippedDuplicate;
        }
    }

    internal static bool IsInboxUniqueConstraintViolation(
        Exception exception,
        BaseDbContext dbContext
    )
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
            {
                return postgres.SqlState == PostgresErrorCodes.UniqueViolation;
            }

            if (current is SqlException sqlServer)
            {
                return sqlServer.Number is 2601 or 2627;
            }

            if (current is OracleException oracle)
            {
                return oracle.Number == 1;
            }
        }

        if (!dbContext.Database.IsRelational())
        {
            return exception is ArgumentException or InvalidOperationException
                && (
                    exception.Message.Contains("same key", StringComparison.OrdinalIgnoreCase)
                    || exception.Message.Contains(
                        "already being tracked",
                        StringComparison.OrdinalIgnoreCase
                    )
                );
        }

        return false;
    }

    private static void ValidateInputs(
        Guid eventId,
        string handlerName,
        Func<CancellationToken, Task> handler
    )
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("EventId must not be empty.", nameof(eventId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(handlerName);
        if (handlerName.Length > MaxHandlerNameLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(handlerName),
                handlerName.Length,
                $"HandlerName cannot exceed {MaxHandlerNameLength} characters."
            );
        }

        ArgumentNullException.ThrowIfNull(handler);
    }

    [LoggerMessage(
        EventId = 97401,
        Level = LogLevel.Debug,
        Message = "Skipping duplicate delivery for event {EventId} and handler {HandlerName}."
    )]
    private static partial void LogDuplicateSkipped(
        ILogger logger,
        Guid eventId,
        string handlerName
    );

    [LoggerMessage(
        EventId = 97402,
        Level = LogLevel.Information,
        Message = "Suppressed concurrent duplicate delivery for event {EventId} and handler {HandlerName}."
    )]
    private static partial void LogDuplicateRaceSuppressed(
        ILogger logger,
        Guid eventId,
        string handlerName
    );
}
