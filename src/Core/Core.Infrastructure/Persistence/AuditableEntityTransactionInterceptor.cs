using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// Completes or discards audit snapshots around explicit EF transactions. SaveChanges can succeed
/// while an enclosing unit of work remains open, so audit publication waits for the actual commit.
/// </summary>
public sealed class AuditableEntityTransactionInterceptor : DbTransactionInterceptor
{
    private readonly AuditableEntityInterceptor _auditInterceptor;

    public AuditableEntityTransactionInterceptor(AuditableEntityInterceptor auditInterceptor)
    {
        _auditInterceptor = auditInterceptor;
    }

    public override void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData)
    {
        if (eventData.Context is not null)
            _auditInterceptor.FlushCommittedChangesAsync(eventData.Context).GetAwaiter().GetResult();

        base.TransactionCommitted(transaction, eventData);
    }

    public override async Task TransactionCommittedAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
            await _auditInterceptor.FlushCommittedChangesAsync(eventData.Context, cancellationToken);

        await base.TransactionCommittedAsync(transaction, eventData, cancellationToken);
    }

    public override void TransactionRolledBack(DbTransaction transaction, TransactionEndEventData eventData)
    {
        if (eventData.Context is not null)
            _auditInterceptor.DiscardPendingChanges(eventData.Context);

        base.TransactionRolledBack(transaction, eventData);
    }

    public override Task TransactionRolledBackAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
            _auditInterceptor.DiscardPendingChanges(eventData.Context);

        return base.TransactionRolledBackAsync(transaction, eventData, cancellationToken);
    }
}
