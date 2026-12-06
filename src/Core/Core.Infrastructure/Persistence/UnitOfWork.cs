using System.Data;
using Core.Application.Common;
using Core.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Core.Infrastructure.Persistence;

/// <summary>
/// Unit of Work implementation for managing database transactions.
/// </summary>
public class UnitOfWork : IUnitOfWork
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

        try
        {
            await _context.SaveChangesAsync(ct);
            await _transaction.CommitAsync(ct);
        }
        catch (Exception failure)
        {
            try
            {
                // A failed flush or commit still needs transaction-scoped cleanup. Use a
                // non-cancelable token so request cancellation cannot skip rollback callbacks.
                await _transaction.RollbackAsync(CancellationToken.None);
            }
            catch (Exception rollbackFailure)
            {
                throw new AggregateException(
                    "Transaction commit failed and rollback cleanup also failed.",
                    failure,
                    rollbackFailure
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
    }

    /// <summary>Rolls back the active transaction even when the originating request was cancelled.</summary>
    /// <param name="ct">The request token is ignored for cleanup so it cannot interrupt rollback.</param>
    public async Task RollbackTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction == null)
        {
            return;
        }

        try
        {
            // Rollback is cleanup: a cancelled request must not cancel the rollback itself. In
            // addition to reverting writes, completion raises EF's transaction interceptor event,
            // which lets transaction-scoped audit state discard the rolled-back outbox rows.
            await _transaction.RollbackAsync(CancellationToken.None);
        }
        finally
        {
            await _transaction.DisposeAsync();
            _transaction = null;
        }
    }

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken ct = default
    )
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(
            async (cancellationToken) =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(
                    cancellationToken
                );
                try
                {
                    await operation(cancellationToken);
                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                }
                catch
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    throw;
                }
            },
            ct
        );
    }

    public async Task ExecuteInTransactionAsync(
        Func<CancellationToken, Task> operation,
        IsolationLevel isolationLevel,
        CancellationToken ct = default
    )
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(
            async (cancellationToken) =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(
                    isolationLevel,
                    cancellationToken
                );
                try
                {
                    await operation(cancellationToken);
                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                }
                catch
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    throw;
                }
            },
            ct
        );
    }

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default
    )
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(
            async (cancellationToken) =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(
                    cancellationToken
                );
                try
                {
                    var result = await operation(cancellationToken);
                    if (result is Result res && !res.IsSuccess)
                    {
                        await transaction.RollbackAsync(CancellationToken.None);
                        return result;
                    }

                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    return result;
                }
                catch
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    throw;
                }
            },
            ct
        );
    }

    public async Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        IsolationLevel isolationLevel,
        CancellationToken ct = default
    )
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(
            async (cancellationToken) =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync(
                    isolationLevel,
                    cancellationToken
                );
                try
                {
                    var result = await operation(cancellationToken);
                    if (result is Result res && !res.IsSuccess)
                    {
                        await transaction.RollbackAsync(CancellationToken.None);
                        return result;
                    }

                    await _context.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    return result;
                }
                catch
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    throw;
                }
            },
            ct
        );
    }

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
            _transaction?.Dispose();
            // NOTE: Do NOT dispose DbContext here - let DI container manage its lifetime
            // _context.Dispose(); // REMOVED - caused issues when other services use context after UnitOfWork disposal
        }
        _disposed = true;
    }

    protected virtual async ValueTask DisposeAsyncCore()
    {
        if (_transaction != null)
        {
            await _transaction.DisposeAsync();
        }
        // NOTE: Do NOT dispose DbContext here - let DI container manage its lifetime
        // await _context.DisposeAsync(); // REMOVED
    }
}
