using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using Core.Application.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.RowLevelSecurity.Interception;

/// <summary>
/// Manages ref-counted ambient PostgreSQL ADO.NET transactions for standalone non-transactional
/// EF Core commands (including <c>AsSplitQuery()</c>) so transaction-local <c>set_config(..., true)</c>
/// stays Supavisor Transaction Mode (<c>:6543</c>) safe.
/// </summary>
internal sealed class RlsAmbientTransactionManager
{
    private readonly RlsSessionStateTracker _tracker;
    private readonly ILogger _logger;
    private readonly ConditionalWeakTable<DbCommand, RlsAmbientTransactionLease> _commandLeases =
        new();
    private readonly ConditionalWeakTable<
        DbConnection,
        RlsAmbientTransactionLease
    > _connectionLeases = new();

    public RlsAmbientTransactionManager(RlsSessionStateTracker tracker, ILogger logger)
    {
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void EnlistOrBegin(
        DbCommand command,
        DbConnection connection,
        DatabaseProvider provider,
        RlsSessionContextSnapshot snapshot,
        string fingerprint
    )
    {
        if (
            _connectionLeases.TryGetValue(connection, out var existingLease)
            && !existingLease.IsFaulted
            && existingLease.Transaction.Connection is { State: ConnectionState.Open }
        )
        {
            Interlocked.Increment(ref existingLease.RefCount);
            command.Transaction = existingLease.Transaction;
            _commandLeases.AddOrUpdate(command, existingLease);
            try
            {
                if (!_tracker.IsTransactionStamped(existingLease.Transaction, fingerprint))
                {
                    RlsProviderSqlAdapter.ApplyContext(
                        connection,
                        existingLease.Transaction,
                        provider,
                        snapshot
                    );
                    _tracker.MarkTransactionStamped(existingLease.Transaction, fingerprint);
                }
            }
            catch
            {
                _commandLeases.Remove(command);
                AbortLease(command, existingLease);
                throw;
            }

            return;
        }

        var tx = connection.BeginTransaction();
        var lease = new RlsAmbientTransactionLease
        {
            Connection = connection,
            Transaction = tx,
            RefCount = 1,
        };
        command.Transaction = tx;
        _connectionLeases.AddOrUpdate(connection, lease);
        _commandLeases.AddOrUpdate(command, lease);
        try
        {
            RlsProviderSqlAdapter.ApplyContext(connection, tx, provider, snapshot);
            _tracker.MarkTransactionStamped(tx, fingerprint);
        }
        catch
        {
            _commandLeases.Remove(command);
            RemoveConnectionLeaseIfMatching(connection, lease);
            RlsAmbientTransactionFinalizer.RollbackAndDispose(command, tx, _tracker, _logger);
            throw;
        }
    }

    public async Task EnlistOrBeginAsync(
        DbCommand command,
        DbConnection connection,
        DatabaseProvider provider,
        RlsSessionContextSnapshot snapshot,
        string fingerprint,
        CancellationToken cancellationToken
    )
    {
        if (
            _connectionLeases.TryGetValue(connection, out var existingLease)
            && !existingLease.IsFaulted
            && existingLease.Transaction.Connection is { State: ConnectionState.Open }
        )
        {
            Interlocked.Increment(ref existingLease.RefCount);
            command.Transaction = existingLease.Transaction;
            _commandLeases.AddOrUpdate(command, existingLease);
            try
            {
                if (!_tracker.IsTransactionStamped(existingLease.Transaction, fingerprint))
                {
                    await RlsProviderSqlAdapter.ApplyContextAsync(
                        connection,
                        existingLease.Transaction,
                        provider,
                        snapshot,
                        cancellationToken
                    );
                    _tracker.MarkTransactionStamped(existingLease.Transaction, fingerprint);
                }
            }
            catch
            {
                _commandLeases.Remove(command);
                await AbortLeaseAsync(command, existingLease);
                throw;
            }

            return;
        }

        var tx = await connection.BeginTransactionAsync(cancellationToken);
        var lease = new RlsAmbientTransactionLease
        {
            Connection = connection,
            Transaction = tx,
            RefCount = 1,
        };
        command.Transaction = tx;
        _connectionLeases.AddOrUpdate(connection, lease);
        _commandLeases.AddOrUpdate(command, lease);
        try
        {
            await RlsProviderSqlAdapter.ApplyContextAsync(
                connection,
                tx,
                provider,
                snapshot,
                cancellationToken
            );
            _tracker.MarkTransactionStamped(tx, fingerprint);
        }
        catch
        {
            _commandLeases.Remove(command);
            RemoveConnectionLeaseIfMatching(connection, lease);
            await RlsAmbientTransactionFinalizer.RollbackAndDisposeAsync(
                command,
                tx,
                _tracker,
                _logger
            );
            throw;
        }
    }

    public void Complete(DbCommand command)
    {
        if (_commandLeases.TryGetValue(command, out var lease))
        {
            _commandLeases.Remove(command);
            ReleaseLease(command, lease);
        }
    }

    public async Task CompleteAsync(DbCommand command, CancellationToken cancellationToken)
    {
        if (_commandLeases.TryGetValue(command, out var lease))
        {
            _commandLeases.Remove(command);
            await ReleaseLeaseAsync(command, lease, cancellationToken);
        }
    }

    public void CompleteReader(DbCommand command, DbDataReader? reader)
    {
        if (!_commandLeases.TryGetValue(command, out var lease))
            return;

        _commandLeases.Remove(command);
        var leaseDecremented = false;
        try
        {
            if (reader is { IsClosed: false })
            {
                reader.Close();
            }

            leaseDecremented = true;
            ReleaseLease(command, lease);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to complete interceptor-managed PostgreSQL RLS transaction during DataReaderDisposing; rolling back and rethrowing."
            );
            lease.MarkFaulted();
            if (!leaseDecremented)
            {
                Interlocked.Decrement(ref lease.RefCount);
            }

            ForceRollbackLease(command, lease);
            throw;
        }
    }

    public async Task CompleteReaderAsync(DbCommand command, DbDataReader? reader)
    {
        if (!_commandLeases.TryGetValue(command, out var lease))
            return;

        _commandLeases.Remove(command);
        var leaseDecremented = false;
        try
        {
            if (reader is { IsClosed: false })
            {
                await reader.CloseAsync();
            }

            leaseDecremented = true;
            await ReleaseLeaseAsync(command, lease, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to complete interceptor-managed PostgreSQL RLS transaction during DataReaderClosingAsync; rolling back and rethrowing."
            );
            lease.MarkFaulted();
            if (!leaseDecremented)
            {
                Interlocked.Decrement(ref lease.RefCount);
            }

            await ForceRollbackLeaseAsync(command, lease);
            throw;
        }
    }

    public void Abort(DbCommand command)
    {
        if (_commandLeases.TryGetValue(command, out var lease))
        {
            _commandLeases.Remove(command);
            AbortLease(command, lease);
        }
    }

    public async Task AbortAsync(DbCommand command)
    {
        if (_commandLeases.TryGetValue(command, out var lease))
        {
            _commandLeases.Remove(command);
            await AbortLeaseAsync(command, lease);
        }
    }

    private void ReleaseLease(DbCommand command, RlsAmbientTransactionLease lease)
    {
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Interlocked.Decrement(ref lease.RefCount) > 0)
            return;

        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (lease.IsFaulted)
        {
            if (lease.TryMarkTerminated())
                RlsAmbientTransactionFinalizer.RollbackAndDispose(
                    command,
                    lease.Transaction,
                    _tracker,
                    _logger
                );
        }
        else if (lease.TryMarkTerminated())
        {
            RlsAmbientTransactionFinalizer.CommitAndDispose(command, lease, _tracker, _logger);
        }
    }

    private async Task ReleaseLeaseAsync(
        DbCommand command,
        RlsAmbientTransactionLease lease,
        CancellationToken cancellationToken
    )
    {
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Interlocked.Decrement(ref lease.RefCount) > 0)
            return;

        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (lease.IsFaulted)
        {
            if (lease.TryMarkTerminated())
                await RlsAmbientTransactionFinalizer.RollbackAndDisposeAsync(
                    command,
                    lease.Transaction,
                    _tracker,
                    _logger
                );
        }
        else if (lease.TryMarkTerminated())
        {
            await RlsAmbientTransactionFinalizer.CommitAndDisposeAsync(
                command,
                lease,
                _tracker,
                _logger,
                cancellationToken
            );
        }
    }

    private void AbortLease(DbCommand command, RlsAmbientTransactionLease lease)
    {
        lease.MarkFaulted();
        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Interlocked.Decrement(ref lease.RefCount) <= 0 && lease.TryMarkTerminated())
            RlsAmbientTransactionFinalizer.RollbackAndDispose(
                command,
                lease.Transaction,
                _tracker,
                _logger
            );
    }

    private async Task AbortLeaseAsync(DbCommand command, RlsAmbientTransactionLease lease)
    {
        lease.MarkFaulted();
        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Interlocked.Decrement(ref lease.RefCount) <= 0 && lease.TryMarkTerminated())
            await RlsAmbientTransactionFinalizer.RollbackAndDisposeAsync(
                command,
                lease.Transaction,
                _tracker,
                _logger
            );
    }

    private void ForceRollbackLease(DbCommand command, RlsAmbientTransactionLease lease)
    {
        lease.MarkFaulted();
        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Volatile.Read(ref lease.RefCount) <= 0 && lease.TryMarkTerminated())
            RlsAmbientTransactionFinalizer.RollbackAndDispose(
                command,
                lease.Transaction,
                _tracker,
                _logger
            );
    }

    private async Task ForceRollbackLeaseAsync(DbCommand command, RlsAmbientTransactionLease lease)
    {
        lease.MarkFaulted();
        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Volatile.Read(ref lease.RefCount) <= 0 && lease.TryMarkTerminated())
            await RlsAmbientTransactionFinalizer.RollbackAndDisposeAsync(
                command,
                lease.Transaction,
                _tracker,
                _logger
            );
    }

    private void RemoveConnectionLeaseIfMatching(
        DbConnection connection,
        RlsAmbientTransactionLease lease
    )
    {
        if (
            _connectionLeases.TryGetValue(connection, out var current)
            && ReferenceEquals(current, lease)
        )
        {
            _connectionLeases.Remove(connection);
        }
    }
}
