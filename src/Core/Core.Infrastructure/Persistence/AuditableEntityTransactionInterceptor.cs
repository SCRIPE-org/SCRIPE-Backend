using System.Data.Common;
using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// Clears or detaches tracked audit outbox rows after explicit EF transactions. SaveChanges can
/// succeed while an enclosing unit of work remains open, so rollback must detach rolled-back rows.
/// </summary>
public sealed class AuditableEntityTransactionInterceptor : DbTransactionInterceptor
{
    private readonly AuditableEntityInterceptor _auditInterceptor;

    /// <summary>
    /// Creates a transaction interceptor that reconciles tracked audit outbox rows with transaction outcomes.
    /// </summary>
    /// <param name="auditInterceptor">The interceptor that owns pending entity-change audit snapshots.</param>
    public AuditableEntityTransactionInterceptor(AuditableEntityInterceptor auditInterceptor)
    {
        _auditInterceptor = auditInterceptor;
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
            TransactionCompletionRegistry.CompleteCommitted(eventData.Context);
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
                cancellationToken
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
            TransactionCompletionRegistry.CompleteRolledBack(eventData.Context);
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
            await TransactionCompletionRegistry.CompleteRolledBackAsync(eventData.Context);
        }

        await base.TransactionRolledBackAsync(transaction, eventData, cancellationToken);
    }

    public override void TransactionFailed(
        DbTransaction transaction,
        TransactionErrorEventData eventData
    )
    {
        if (eventData.Context is not null)
        {
            _auditInterceptor.DiscardPendingChanges(eventData.Context);
            TransactionCompletionRegistry.CompleteRolledBack(eventData.Context);
        }

        base.TransactionFailed(transaction, eventData);
    }

    public override async Task TransactionFailedAsync(
        DbTransaction transaction,
        TransactionErrorEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        if (eventData.Context is not null)
        {
            _auditInterceptor.DiscardPendingChanges(eventData.Context);
            await TransactionCompletionRegistry.CompleteRolledBackAsync(eventData.Context);
        }

        await base.TransactionFailedAsync(transaction, eventData, cancellationToken);
    }
}
