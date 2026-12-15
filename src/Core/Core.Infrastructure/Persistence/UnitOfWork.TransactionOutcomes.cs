using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Core.Infrastructure.Persistence;

public partial class UnitOfWork
{
    /// <inheritdoc />
    public bool HasActiveTransaction =>
        TransactionCompletionRegistry.HasActiveTransaction(_context);

    /// <inheritdoc />
    public bool TryDeferDisposalUntilTransactionEnd(IAsyncDisposable resource) =>
        TransactionCompletionRegistry.TryDeferDisposal(_context, resource);

    /// <inheritdoc />
    public bool TryRegisterPostCommitAction(Func<CancellationToken, Task> action) =>
        TransactionCompletionRegistry.TryRegisterPostCommitAction(_context, action);

    private async Task<T> ExecuteInTransactionCoreAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        System.Data.IsolationLevel? isolationLevel,
        CancellationToken ct
    )
    {
        // Enlist in any active relational transaction (e.g. opened by IdempotencyBehavior) so
        // handlers using IUnitOfWork.ExecuteInTransactionAsync do not collide with
        // RelationalConnection.EnsureNoTransactions() or RetryingExecutionStrategy limits.
        var ambientTransaction = _context.Database.CurrentTransaction;
        if (ambientTransaction is not null)
        {
            return await ExecuteInAmbientTransactionAsync(ambientTransaction, operation, ct);
        }

        var strategy = _context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(
            async (cancellationToken) =>
            {
                await using var transaction = isolationLevel.HasValue
                    ? await _context.Database.BeginTransactionAsync(
                        isolationLevel.Value,
                        cancellationToken
                    )
                    : await _context.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    var result = await operation(cancellationToken);
                    if (result is Result res && !res.IsSuccess)
                    {
                        try
                        {
                            await transaction.RollbackAsync(CancellationToken.None);
                        }
                        finally
                        {
                            await TransactionCompletionRegistry.CompleteRolledBackAsync(_context);
                        }
                        return result;
                    }

                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    await TransactionCompletionRegistry.CompleteCommittedAsync(
                        _context,
                        cancellationToken
                    );
                    return result;
                }
                catch
                {
                    try
                    {
                        await transaction.RollbackAsync(CancellationToken.None);
                    }
                    finally
                    {
                        await TransactionCompletionRegistry.CompleteRolledBackAsync(_context);
                    }
                    throw;
                }
            },
            ct
        );
    }

    private async Task<T> ExecuteInAmbientTransactionAsync<T>(
        IDbContextTransaction ambientTransaction,
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct
    )
    {
        var actionCheckpoint = TransactionCompletionRegistry.CapturePostCommitActionCheckpoint(
            _context
        );
        var savepointName = ambientTransaction.SupportsSavepoints
            ? $"uow_{Guid.NewGuid():N}"[..24]
            : null;
        if (savepointName is not null)
        {
            await ambientTransaction.CreateSavepointAsync(savepointName, ct);
        }

        try
        {
            var result = await operation(ct);
            if (result is Result res && !res.IsSuccess)
            {
                if (savepointName is not null)
                {
                    try
                    {
                        await ambientTransaction.RollbackToSavepointAsync(
                            savepointName,
                            CancellationToken.None
                        );
                    }
                    finally
                    {
                        TransactionCompletionRegistry.RollbackPostCommitActionsToCheckpoint(
                            _context,
                            actionCheckpoint
                        );
                    }
                }
                return result;
            }

            await _context.SaveChangesAsync(ct);
            if (savepointName is not null)
            {
                await ambientTransaction.ReleaseSavepointAsync(savepointName, ct);
            }
            return result;
        }
        catch
        {
            if (savepointName is not null)
            {
                try
                {
                    await ambientTransaction.RollbackToSavepointAsync(
                        savepointName,
                        CancellationToken.None
                    );
                }
                catch
                {
                    // Preserve the originating exception; the outer transaction owner rolls back on catch.
                }
                finally
                {
                    TransactionCompletionRegistry.RollbackPostCommitActionsToCheckpoint(
                        _context,
                        actionCheckpoint
                    );
                }
            }

            throw;
        }
    }
}
