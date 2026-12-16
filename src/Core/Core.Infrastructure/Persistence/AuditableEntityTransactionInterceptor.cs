using System.Data.Common;
using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// Clears or detaches tracked audit outbox rows after confirmed explicit EF transactions.
/// Reconciles audit state and deferred resources solely on confirmed commit or rollback so
/// nonterminal errors (such as savepoint failures) leave outer transaction state intact, while
/// pruning stale registrations from prior disposed transactions when a new transaction begins.
/// </summary>
public sealed class AuditableEntityTransactionInterceptor : DbTransactionInterceptor
{
    private readonly AuditableEntityInterceptor _auditInterceptor;
    private readonly ILogger<AuditableEntityTransactionInterceptor>? _logger;

    /// <summary>
    /// Creates a transaction interceptor that reconciles tracked audit outbox rows with transaction outcomes.
    /// </summary>
    /// <param name="auditInterceptor">The interceptor that owns pending entity-change audit snapshots.</param>
    /// <param name="logger">Optional diagnostic logger for post-commit and lease-release failures.</param>
    public AuditableEntityTransactionInterceptor(
        AuditableEntityInterceptor auditInterceptor,
        ILogger<AuditableEntityTransactionInterceptor>? logger = null
    )
    {
        _auditInterceptor = auditInterceptor;
        _logger = logger;
    }

    public override DbTransaction TransactionStarted(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result
    )
    {
        if (eventData.Context is not null)
        {
            TransactionCompletionRegistry.DiscardStaleTransactions(
                eventData.Context,
                eventData.TransactionId,
                _logger
            );
        }

        return base.TransactionStarted(connection, eventData, result);
    }

    public override async ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not null)
        {
            await TransactionCompletionRegistry.DiscardStaleTransactionsAsync(
                eventData.Context,
                eventData.TransactionId,
                _logger
            );
        }

        return await base.TransactionStartedAsync(connection, eventData, result, cancellationToken);
    }

    public override void TransactionCommitted(
        DbTransaction transaction,
        TransactionEndEventData eventData
    )
    {
        if (eventData.Context is not null)
        {
            _auditInterceptor
                .FlushCommittedChangesAsync(eventData.Context)
                .GetAwaiter()
                .GetResult();
            TransactionCompletionRegistry.CompleteCommitted(
                eventData.Context,
                _logger,
                eventData.TransactionId
            );
        }

        base.TransactionCommitted(transaction, eventData);
    }

    public override async Task TransactionCommittedAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not null)
        {
            await _auditInterceptor.FlushCommittedChangesAsync(
                eventData.Context,
                cancellationToken
            );
            await TransactionCompletionRegistry.CompleteCommittedAsync(
                eventData.Context,
                cancellationToken,
                _logger,
                eventData.TransactionId
            );
        }

        await base.TransactionCommittedAsync(transaction, eventData, cancellationToken);
    }

    public override void TransactionRolledBack(
        DbTransaction transaction,
        TransactionEndEventData eventData
    )
    {
        if (eventData.Context is not null)
        {
            _auditInterceptor.DiscardPendingChanges(eventData.Context);
            TransactionCompletionRegistry.CompleteRolledBack(
                eventData.Context,
                _logger,
                eventData.TransactionId
            );
        }

        base.TransactionRolledBack(transaction, eventData);
    }

    public override async Task TransactionRolledBackAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not null)
        {
            _auditInterceptor.DiscardPendingChanges(eventData.Context);
            await TransactionCompletionRegistry.CompleteRolledBackAsync(
                eventData.Context,
                _logger,
                eventData.TransactionId
            );
        }

        await base.TransactionRolledBackAsync(transaction, eventData, cancellationToken);
    }
}
