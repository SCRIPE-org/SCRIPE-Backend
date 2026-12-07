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
        if (TryReuseActiveLease(connection, command, out var existingLease))
        {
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
        var lease = RegisterNewLease(connection, command, tx);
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
        if (TryReuseActiveLease(connection, command, out var existingLease))
        {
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
        var lease = RegisterNewLease(connection, command, tx);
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

    private bool TryReuseActiveLease(
        DbConnection connection,
        DbCommand command,
        out RlsAmbientTransactionLease existingLease
    )
    {
        if (
            _connectionLeases.TryGetValue(connection, out var lease)
            && !lease.IsFaulted
            && lease.Transaction.Connection is { State: ConnectionState.Open }
        )
        {
            Interlocked.Increment(ref lease.RefCount);
            command.Transaction = lease.Transaction;
            _commandLeases.AddOrUpdate(command, lease);
            existingLease = lease;
            return true;
        }

        existingLease = null!;
        return false;
    }

    private RlsAmbientTransactionLease RegisterNewLease(
        DbConnection connection,
        DbCommand command,
        DbTransaction tx
    )
    {
        var lease = new RlsAmbientTransactionLease
        {
            Connection = connection,
            Transaction = tx,
            RefCount = 1,
        };
        command.Transaction = tx;
        _connectionLeases.AddOrUpdate(connection, lease);
        _commandLeases.AddOrUpdate(command, lease);
        return lease;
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
        if (MarkFaultedAndDecrement(command, lease) <= 0 && lease.TryMarkTerminated())
            RlsAmbientTransactionFinalizer.RollbackAndDispose(
                command,
                lease.Transaction,
                _tracker,
                _logger
            );
    }

    private async Task AbortLeaseAsync(DbCommand command, RlsAmbientTransactionLease lease)
    {
        if (MarkFaultedAndDecrement(command, lease) <= 0 && lease.TryMarkTerminated())
            await RlsAmbientTransactionFinalizer.RollbackAndDisposeAsync(
                command,
                lease.Transaction,
                _tracker,
                _logger
            );
    }

    private void ForceRollbackLease(DbCommand command, RlsAmbientTransactionLease lease)
    {
        DetachFaultedLease(command, lease);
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
        DetachFaultedLease(command, lease);
        if (Volatile.Read(ref lease.RefCount) <= 0 && lease.TryMarkTerminated())
            await RlsAmbientTransactionFinalizer.RollbackAndDisposeAsync(
                command,
                lease.Transaction,
                _tracker,
                _logger
            );
    }

    private int MarkFaultedAndDecrement(DbCommand command, RlsAmbientTransactionLease lease)
    {
        DetachFaultedLease(command, lease);
        return Interlocked.Decrement(ref lease.RefCount);
    }

    private void DetachFaultedLease(DbCommand command, RlsAmbientTransactionLease lease)
    {
        lease.MarkFaulted();
        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;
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
