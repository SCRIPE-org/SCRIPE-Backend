using System.Data;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// Unit of Work implementation for managing database transactions.
/// </summary>
public partial class UnitOfWork : IUnitOfWork
{
    private readonly DbContext _context;
    private IDbContextTransaction? _transaction;
    private bool _disposed;

    public UnitOfWork(DbContext context)
    {
        _context = context;
    }

    public async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        return await _context.SaveChangesAsync(ct);
    }

    public async Task BeginTransactionAsync(CancellationToken ct = default)
    {
        _transaction = await _context.Database.BeginTransactionAsync(ct);
    }

    public async Task BeginTransactionAsync(
        IsolationLevel isolationLevel,
        CancellationToken ct = default
    )
    {
        _transaction = await _context.Database.BeginTransactionAsync(isolationLevel, ct);
    }

    public async Task CommitTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction == null)
        {
            throw new InvalidOperationException("No transaction has been started");
        }

        var committedTxId = _transaction.TransactionId;
        var committed = false;
        try
        {
            await _context.SaveChangesAsync(ct);
            await _transaction.CommitAsync(ct);
            committed = true;
        }
        catch (Exception failure)
        {
            Exception? capturedRollbackFailure = null;
            try
            {
                // A failed flush or commit still needs transaction-scoped cleanup. Use a
                // non-cancelable token so request cancellation cannot skip rollback callbacks.
                await _transaction.RollbackAsync(CancellationToken.None);
            }
            catch (Exception rollbackFailure)
            {
                capturedRollbackFailure = rollbackFailure;
            }
            finally
            {
                try
                {
                    await _transaction.DisposeAsync();
                }
                catch (Exception disposeFailure)
                {
                    capturedRollbackFailure ??= disposeFailure;
                }
                finally
                {
                    _transaction = null;
                    await TransactionCompletionRegistry.CompleteRolledBackAsync(
                        _context,
                        transactionId: committedTxId
                    );
                }
            }

            if (capturedRollbackFailure is not null)
            {
                throw new AggregateException(
                    "Transaction commit failed and rollback cleanup also failed.",
                    failure,
                    capturedRollbackFailure
                );
            }

            throw;
        }
        finally
        {
            if (_transaction != null)
            {
                await _transaction.DisposeAsync();
                _transaction = null;
            }
        }

        if (committed)
        {
            await TransactionCompletionRegistry.CompleteCommittedAsync(
                _context,
                ct,
                transactionId: committedTxId
            );
        }
    }

    /// <summary>Rolls back the active transaction even when the originating request was cancelled.</summary>
    /// <param name="ct">The request token is ignored for cleanup so it cannot interrupt rollback.</param>
    public async Task RollbackTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction == null)
        {
            return;
        }

        var txId = _transaction.TransactionId;
        try
        {
            // Rollback is cleanup: a cancelled request must not cancel the rollback itself. In
            // addition to reverting writes, completion raises EF's transaction interceptor event,
            // which lets transaction-scoped audit state discard the rolled-back outbox rows.
            await _transaction.RollbackAsync(CancellationToken.None);
        }
        finally
        {
            try
            {
                await _transaction.DisposeAsync();
            }
            finally
            {
                _transaction = null;
                await TransactionCompletionRegistry.CompleteRolledBackAsync(
                    _context,
                    transactionId: txId
                );
            }
        }
    }

    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken ct = default
    ) =>
        ExecuteInTransactionCoreAsync<object?>(
            async token =>
            {
                await operation(token);
                return null;
            },
            isolationLevel: null,
            ct
        );

    public Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        IsolationLevel isolationLevel,
        CancellationToken ct = default
    ) =>
        ExecuteInTransactionCoreAsync<object?>(
            async token =>
            {
                await operation(token);
                return null;
            },
            isolationLevel,
            ct
        );

    public Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default
    ) => ExecuteInTransactionCoreAsync(operation, isolationLevel: null, ct);

    public Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        IsolationLevel isolationLevel,
        CancellationToken ct = default
    ) => ExecuteInTransactionCoreAsync(operation, isolationLevel, ct);

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore();
        Dispose(false);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            var ownedTransaction = _transaction;
            _transaction = null;
            if (ownedTransaction is not null)
            {
                var ownedTxId = ownedTransaction.TransactionId;
                try
                {
                    ownedTransaction.Dispose();
                }
                finally
                {
                    TransactionCompletionRegistry.CompleteRolledBack(
                        _context,
                        transactionId: ownedTxId
                    );
                }
            }
            // NOTE: Do NOT dispose DbContext here - let DI container manage its lifetime
            // _context.Dispose(); // REMOVED - caused issues when other services use context after UnitOfWork disposal
        }
        _disposed = true;
    }

    protected virtual async ValueTask DisposeAsyncCore()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        var ownedTransaction = _transaction;
        _transaction = null;
        if (ownedTransaction is not null)
        {
            var ownedTxId = ownedTransaction.TransactionId;
            try
            {
                await ownedTransaction.DisposeAsync();
            }
            finally
            {
                await TransactionCompletionRegistry.CompleteRolledBackAsync(
                    _context,
                    transactionId: ownedTxId
                );
            }
        }
        // NOTE: Do NOT dispose DbContext here - let DI container manage its lifetime
        // await _context.DisposeAsync(); // REMOVED
    }
}
