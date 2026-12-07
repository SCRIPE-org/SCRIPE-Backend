using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using Core.Application.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Scoped <see cref="DbCommandInterceptor"/> ensuring every relational SQL statement executes
/// under an up-to-date Row-Level Security context without ever rewriting <see cref="DbCommand.CommandText"/>.
/// <para>
/// On PostgreSQL (both direct <c>:5432</c> and Supavisor Transaction Mode <c>:6543</c>):
/// standalone non-transactional commands (<c>command.Transaction == null</c>) are wrapped in a
/// lightweight ADO.NET <see cref="DbTransaction"/> with <c>set_config(..., true)</c> and committed
/// on completion or rolled back on failure/cancellation. Commands already inside an explicit
/// transaction pay zero round-trips unless the ambient RLS fingerprint changed mid-transaction.
/// </para>
/// <para>
/// On SQL Server and Oracle: re-stamps connection-scoped session context whenever the ambient
/// RLS fingerprint changes relative to the last stamped fingerprint on that connection.
/// </para>
/// </summary>
public sealed class RlsDbCommandInterceptor : DbCommandInterceptor
{
    private readonly IRlsContextAccessor _contextAccessor;
    private readonly RlsSessionStateTracker _tracker;
    private readonly IOptions<RowLevelSecurityOptions> _options;
    private readonly ILogger<RlsDbCommandInterceptor> _logger;
    private readonly ConditionalWeakTable<DbCommand, AmbientTransactionLease> _ambientTransactions = new();
    private readonly ConditionalWeakTable<DbConnection, AmbientTransactionLease> _connectionAmbientTransactions = new();

    private sealed class AmbientTransactionLease
    {
        private int _faulted;
        private int _terminated;

        public required DbConnection Connection { get; init; }
        public required DbTransaction Transaction { get; init; }
        public int RefCount;

        public bool IsFaulted => Volatile.Read(ref _faulted) != 0;

        public void MarkFaulted() => Interlocked.Exchange(ref _faulted, 1);

        public bool TryMarkTerminated() => Interlocked.CompareExchange(ref _terminated, 1, 0) == 0;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RlsDbCommandInterceptor"/> class.
    /// </summary>
    public RlsDbCommandInterceptor(
        IRlsContextAccessor contextAccessor,
        RlsSessionStateTracker tracker,
        IOptions<RowLevelSecurityOptions> options,
        ILogger<RlsDbCommandInterceptor> logger
    )
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result
    )
    {
        if (!result.HasResult)
        {
            EnsureCommandContext(command, eventData.Context);
        }

        return base.ReaderExecuting(command, eventData, result);
    }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default
    )
    {
        if (!result.HasResult)
        {
            await EnsureCommandContextAsync(command, eventData.Context, cancellationToken);
        }

        return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result
    )
    {
        if (!result.HasResult)
        {
            EnsureCommandContext(command, eventData.Context);
        }

        return base.ScalarExecuting(command, eventData, result);
    }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default
    )
    {
        if (!result.HasResult)
        {
            await EnsureCommandContextAsync(command, eventData.Context, cancellationToken);
        }

        return await base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result
    )
    {
        if (!result.HasResult)
        {
            EnsureCommandContext(command, eventData.Context);
        }

        return base.NonQueryExecuting(command, eventData, result);
    }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        if (!result.HasResult)
        {
            await EnsureCommandContextAsync(command, eventData.Context, cancellationToken);
        }

        return await base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult> DataReaderClosingAsync(
        DbCommand command,
        DataReaderClosingEventData eventData,
        InterceptionResult result
    )
    {
        if (_ambientTransactions.TryGetValue(command, out var lease))
        {
            _ambientTransactions.Remove(command);
            var leaseDecremented = false;
            try
            {
                // Close the active data reader asynchronously before committing on Npgsql so the
                // connection does not throw NpgsqlOperationInProgressException or block thread-pool threads.
                if (eventData.DataReader is { IsClosed: false })
                {
                    await eventData.DataReader.CloseAsync();
                }

                leaseDecremented = true;
                await ReleaseAmbientLeaseAsync(command, lease, CancellationToken.None);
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

        return await base.DataReaderClosingAsync(command, eventData, result);
    }

    /// <inheritdoc />
    public override InterceptionResult DataReaderDisposing(
        DbCommand command,
        DataReaderDisposingEventData eventData,
        InterceptionResult result
    )
    {
        if (_ambientTransactions.TryGetValue(command, out var lease))
        {
            _ambientTransactions.Remove(command);
            var leaseDecremented = false;
            try
            {
                // Close the active data reader before committing on Npgsql so the connection
                // does not throw NpgsqlOperationInProgressException while sending COMMIT.
                if (eventData.DataReader is { IsClosed: false })
                {
                    eventData.DataReader.Close();
                }

                leaseDecremented = true;
                ReleaseAmbientLease(command, lease);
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

        return base.DataReaderDisposing(command, eventData, result);
    }

    /// <inheritdoc />
    public override object? ScalarExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result
    )
    {
        CompleteTrackedAmbientTransaction(command);
        return base.ScalarExecuted(command, eventData, result);
    }

    /// <inheritdoc />
    public override async ValueTask<object?> ScalarExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result,
        CancellationToken cancellationToken = default
    )
    {
        if (cancellationToken.IsCancellationRequested)
        {
            await AbortTrackedAmbientTransactionAsync(command);
        }
        else
        {
            await CompleteTrackedAmbientTransactionAsync(command, cancellationToken);
        }

        return await base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override int NonQueryExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result
    )
    {
        CompleteTrackedAmbientTransaction(command);
        return base.NonQueryExecuted(command, eventData, result);
    }

    /// <inheritdoc />
    public override async ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default
    )
    {
        if (cancellationToken.IsCancellationRequested)
        {
            await AbortTrackedAmbientTransactionAsync(command);
        }
        else
        {
            await CompleteTrackedAmbientTransactionAsync(command, cancellationToken);
        }

        return await base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override void CommandFailed(DbCommand command, CommandErrorEventData eventData)
    {
        AbortTrackedAmbientTransaction(command);
        base.CommandFailed(command, eventData);
    }

    /// <inheritdoc />
    public override async Task CommandFailedAsync(
        DbCommand command,
        CommandErrorEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        await AbortTrackedAmbientTransactionAsync(command);
        await base.CommandFailedAsync(command, eventData, cancellationToken);
    }

    /// <inheritdoc />
    public override void CommandCanceled(DbCommand command, CommandEndEventData eventData)
    {
        AbortTrackedAmbientTransaction(command);
        base.CommandCanceled(command, eventData);
    }

    /// <inheritdoc />
    public override async Task CommandCanceledAsync(
        DbCommand command,
        CommandEndEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        await AbortTrackedAmbientTransactionAsync(command);
        await base.CommandCanceledAsync(command, eventData, cancellationToken);
    }

    private void EnsureCommandContext(DbCommand command, DbContext? context)
    {
        if (!ShouldIntercept(command, context, out var provider))
            return;

        var connection = command.Connection!;
        var snapshot = _contextAccessor.Capture();
        var fingerprint = snapshot.ComputeFingerprint();

        if (provider == DatabaseProvider.PostgreSql)
        {
            if (command.Transaction is not null)
            {
                if (!_tracker.IsTransactionStamped(command.Transaction, fingerprint))
                {
                    RlsProviderSqlAdapter.ApplyContext(
                        connection,
                        command.Transaction,
                        provider,
                        snapshot
                    );
                    _tracker.MarkTransactionStamped(command.Transaction, fingerprint);
                }

                return;
            }

            if (CannotWrapInPostgreSqlTransaction(command.CommandText))
                return;

            // If an ambient System.Transactions.TransactionScope is active, the connection is
            // already enlisted and calling connection.BeginTransaction() would throw.
            if (System.Transactions.Transaction.Current is not null)
            {
                RlsProviderSqlAdapter.ApplyContext(
                    connection,
                    transaction: null,
                    provider,
                    snapshot
                );
                return;
            }

            // Reuse an active interceptor-managed ambient transaction on the same connection
            // (e.g. EF Core AsSplitQuery() issuing child queries before parent DataReaderDisposing).
            if (
                _connectionAmbientTransactions.TryGetValue(connection, out var existingLease)
                && !existingLease.IsFaulted
                && existingLease.Transaction.Connection is { State: ConnectionState.Open }
            )
            {
                Interlocked.Increment(ref existingLease.RefCount);
                command.Transaction = existingLease.Transaction;
                _ambientTransactions.AddOrUpdate(command, existingLease);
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
                    _ambientTransactions.Remove(command);
                    AbortAmbientLease(command, existingLease);
                    throw;
                }

                return;
            }

            var tx = connection.BeginTransaction();
            var lease = new AmbientTransactionLease
            {
                Connection = connection,
                Transaction = tx,
                RefCount = 1,
            };
            command.Transaction = tx;
            _connectionAmbientTransactions.AddOrUpdate(connection, lease);
            _ambientTransactions.AddOrUpdate(command, lease);
            try
            {
                RlsProviderSqlAdapter.ApplyContext(connection, tx, provider, snapshot);
                _tracker.MarkTransactionStamped(tx, fingerprint);
            }
            catch
            {
                _ambientTransactions.Remove(command);
                RemoveConnectionLeaseIfMatching(connection, lease);
                RollbackAndDisposeAmbientTransaction(command, tx);
                throw;
            }

            return;
        }

        // SQL Server / Oracle: connection-scoped session context
        if (!_tracker.IsConnectionStamped(connection, fingerprint))
        {
            RlsProviderSqlAdapter.ApplyContext(connection, command.Transaction, provider, snapshot);
            _tracker.MarkConnectionStamped(connection, fingerprint);
        }
    }

    private async Task EnsureCommandContextAsync(
        DbCommand command,
        DbContext? context,
        CancellationToken cancellationToken
    )
    {
        if (!ShouldIntercept(command, context, out var provider))
            return;

        var connection = command.Connection!;
        var snapshot = _contextAccessor.Capture();
        var fingerprint = snapshot.ComputeFingerprint();

        if (provider == DatabaseProvider.PostgreSql)
        {
            if (command.Transaction is not null)
            {
                if (!_tracker.IsTransactionStamped(command.Transaction, fingerprint))
                {
                    await RlsProviderSqlAdapter.ApplyContextAsync(
                        connection,
                        command.Transaction,
                        provider,
                        snapshot,
                        cancellationToken
                    );
                    _tracker.MarkTransactionStamped(command.Transaction, fingerprint);
                }

                return;
            }

            if (CannotWrapInPostgreSqlTransaction(command.CommandText))
                return;

            cancellationToken.ThrowIfCancellationRequested();

            // If an ambient System.Transactions.TransactionScope is active, the connection is
            // already enlisted and calling connection.BeginTransactionAsync() would throw.
            if (System.Transactions.Transaction.Current is not null)
            {
                await RlsProviderSqlAdapter.ApplyContextAsync(
                    connection,
                    transaction: null,
                    provider,
                    snapshot,
                    cancellationToken
                );
                return;
            }

            // Reuse an active interceptor-managed ambient transaction on the same connection
            // (e.g. EF Core AsSplitQuery() issuing child queries before parent DataReaderDisposing).
            if (
                _connectionAmbientTransactions.TryGetValue(connection, out var existingLease)
                && !existingLease.IsFaulted
                && existingLease.Transaction.Connection is { State: ConnectionState.Open }
            )
            {
                Interlocked.Increment(ref existingLease.RefCount);
                command.Transaction = existingLease.Transaction;
                _ambientTransactions.AddOrUpdate(command, existingLease);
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
                    _ambientTransactions.Remove(command);
                    await AbortAmbientLeaseAsync(command, existingLease);
                    throw;
                }

                return;
            }

            var tx = await connection.BeginTransactionAsync(cancellationToken);
            var lease = new AmbientTransactionLease
            {
                Connection = connection,
                Transaction = tx,
                RefCount = 1,
            };
            command.Transaction = tx;
            _connectionAmbientTransactions.AddOrUpdate(connection, lease);
            _ambientTransactions.AddOrUpdate(command, lease);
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
                _ambientTransactions.Remove(command);
                RemoveConnectionLeaseIfMatching(connection, lease);
                await RollbackAndDisposeAmbientTransactionAsync(command, tx);
                throw;
            }

            return;
        }

        // SQL Server / Oracle: connection-scoped session context
        if (!_tracker.IsConnectionStamped(connection, fingerprint))
        {
            await RlsProviderSqlAdapter.ApplyContextAsync(
                connection,
                command.Transaction,
                provider,
                snapshot,
                cancellationToken
            );
            _tracker.MarkConnectionStamped(connection, fingerprint);
        }
    }

    private bool ShouldIntercept(
        DbCommand command,
        DbContext? context,
        out DatabaseProvider provider
    )
    {
        provider = default;

        if (!_options.Value.IsActive || RlsProviderSqlAdapter.IsReentrancyActive)
            return false;

        if (RlsProviderSqlAdapter.IsInternalRlsCommand(command))
            return false;

        if (command.Connection is null || command.Connection.State != ConnectionState.Open)
            return false;

        var resolved = RlsProviderSqlAdapter.ResolveProvider(command.Connection, context);
        if (resolved is null)
            return false;

        provider = resolved.Value;
        return true;
    }

    private void CompleteTrackedAmbientTransaction(DbCommand command)
    {
        if (_ambientTransactions.TryGetValue(command, out var lease))
        {
            _ambientTransactions.Remove(command);
            ReleaseAmbientLease(command, lease);
        }
    }

    private async Task CompleteTrackedAmbientTransactionAsync(
        DbCommand command,
        CancellationToken cancellationToken
    )
    {
        if (_ambientTransactions.TryGetValue(command, out var lease))
        {
            _ambientTransactions.Remove(command);
            await ReleaseAmbientLeaseAsync(command, lease, cancellationToken);
        }
    }

    private void AbortTrackedAmbientTransaction(DbCommand command)
    {
        if (_ambientTransactions.TryGetValue(command, out var lease))
        {
            _ambientTransactions.Remove(command);
            AbortAmbientLease(command, lease);
        }
    }

    private async Task AbortTrackedAmbientTransactionAsync(DbCommand command)
    {
        if (_ambientTransactions.TryGetValue(command, out var lease))
        {
            _ambientTransactions.Remove(command);
            await AbortAmbientLeaseAsync(command, lease);
        }
    }

    private void ReleaseAmbientLease(DbCommand command, AmbientTransactionLease lease)
    {
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Interlocked.Decrement(ref lease.RefCount) > 0)
            return;

        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (lease.IsFaulted)
        {
            if (lease.TryMarkTerminated())
            {
                RollbackAndDisposeAmbientTransaction(command, lease.Transaction);
            }
        }
        else if (lease.TryMarkTerminated())
        {
            CommitAndDisposeAmbientTransaction(command, lease);
        }
    }

    private async Task ReleaseAmbientLeaseAsync(
        DbCommand command,
        AmbientTransactionLease lease,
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
            {
                await RollbackAndDisposeAmbientTransactionAsync(command, lease.Transaction);
            }
        }
        else if (lease.TryMarkTerminated())
        {
            await CommitAndDisposeAmbientTransactionAsync(command, lease, cancellationToken);
        }
    }

    private void AbortAmbientLease(DbCommand command, AmbientTransactionLease lease)
    {
        lease.MarkFaulted();
        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Interlocked.Decrement(ref lease.RefCount) > 0)
            return;

        if (lease.TryMarkTerminated())
        {
            RollbackAndDisposeAmbientTransaction(command, lease.Transaction);
        }
    }

    private async Task AbortAmbientLeaseAsync(DbCommand command, AmbientTransactionLease lease)
    {
        lease.MarkFaulted();
        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Interlocked.Decrement(ref lease.RefCount) > 0)
            return;

        if (lease.TryMarkTerminated())
        {
            await RollbackAndDisposeAmbientTransactionAsync(command, lease.Transaction);
        }
    }

    private void ForceRollbackLease(DbCommand command, AmbientTransactionLease lease)
    {
        lease.MarkFaulted();
        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Volatile.Read(ref lease.RefCount) <= 0 && lease.TryMarkTerminated())
        {
            RollbackAndDisposeAmbientTransaction(command, lease.Transaction);
        }
    }

    private async Task ForceRollbackLeaseAsync(DbCommand command, AmbientTransactionLease lease)
    {
        lease.MarkFaulted();
        RemoveConnectionLeaseIfMatching(lease.Connection, lease);
        if (ReferenceEquals(command.Transaction, lease.Transaction))
            command.Transaction = null;

        if (Volatile.Read(ref lease.RefCount) <= 0 && lease.TryMarkTerminated())
        {
            await RollbackAndDisposeAmbientTransactionAsync(command, lease.Transaction);
        }
    }

    private void RemoveConnectionLeaseIfMatching(
        DbConnection connection,
        AmbientTransactionLease lease
    )
    {
        if (
            _connectionAmbientTransactions.TryGetValue(connection, out var current)
            && ReferenceEquals(current, lease)
        )
        {
            _connectionAmbientTransactions.Remove(connection);
        }
    }

    private void CommitAndDisposeAmbientTransaction(
        DbCommand command,
        AmbientTransactionLease lease
    )
    {
        var tx = lease.Transaction;
        try
        {
            if (ReferenceEquals(command.Transaction, tx))
                command.Transaction = null;

            if (tx.Connection is { State: ConnectionState.Open })
            {
                tx.Commit();
            }
        }
        catch
        {
            lease.MarkFaulted();
            try
            {
                if (tx.Connection is { State: ConnectionState.Open })
                {
                    tx.Rollback();
                }
            }
            catch (Exception rollbackEx)
            {
                _logger.LogDebug(
                    rollbackEx,
                    "Best-effort rollback after failed commit of interceptor-managed PostgreSQL RLS transaction encountered an error."
                );
            }

            throw;
        }
        finally
        {
            _tracker.ClearTransaction(tx);
            tx.Dispose();
        }
    }

    private async Task CommitAndDisposeAmbientTransactionAsync(
        DbCommand command,
        AmbientTransactionLease lease,
        CancellationToken cancellationToken
    )
    {
        var tx = lease.Transaction;
        try
        {
            if (ReferenceEquals(command.Transaction, tx))
                command.Transaction = null;

            if (tx.Connection is { State: ConnectionState.Open })
            {
                await tx.CommitAsync(cancellationToken);
            }
        }
        catch
        {
            lease.MarkFaulted();
            try
            {
                if (tx.Connection is { State: ConnectionState.Open })
                {
                    await tx.RollbackAsync(CancellationToken.None);
                }
            }
            catch (Exception rollbackEx)
            {
                _logger.LogDebug(
                    rollbackEx,
                    "Best-effort async rollback after failed commit of interceptor-managed PostgreSQL RLS transaction encountered an error."
                );
            }

            throw;
        }
        finally
        {
            _tracker.ClearTransaction(tx);
            await tx.DisposeAsync();
        }
    }

    private void RollbackAndDisposeAmbientTransaction(DbCommand command, DbTransaction tx)
    {
        try
        {
            if (ReferenceEquals(command.Transaction, tx))
                command.Transaction = null;

            if (tx.Connection is { State: ConnectionState.Open })
            {
                tx.Rollback();
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(
                ex,
                "Best-effort rollback of interceptor-managed PostgreSQL RLS transaction encountered an error."
            );
        }
        finally
        {
            _tracker.ClearTransaction(tx);
            try
            {
                tx.Dispose();
            }
            catch
            {
                // Ignore disposal errors when connection was already aborted.
            }
        }
    }

    private async Task RollbackAndDisposeAmbientTransactionAsync(DbCommand command, DbTransaction tx)
    {
        try
        {
            if (ReferenceEquals(command.Transaction, tx))
                command.Transaction = null;

            if (tx.Connection is { State: ConnectionState.Open })
            {
                await tx.RollbackAsync(CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(
                ex,
                "Best-effort async rollback of interceptor-managed PostgreSQL RLS transaction encountered an error."
            );
        }
        finally
        {
            _tracker.ClearTransaction(tx);
            try
            {
                await tx.DisposeAsync();
            }
            catch
            {
                // Ignore disposal errors when connection was already aborted.
            }
        }
    }

    internal static bool CannotWrapInPostgreSqlTransaction(string? commandText)
    {
        if (string.IsNullOrWhiteSpace(commandText))
            return false;

        var tokens = ReadLeadingSqlKeywords(commandText, maxTokens: 5);
        if (tokens.Count == 0)
            return false;

        var first = tokens[0];
        if (first.Equals("VACUUM", StringComparison.OrdinalIgnoreCase))
            return true;

        if (
            tokens.Count >= 2
            && (
                (
                    first.Equals("CREATE", StringComparison.OrdinalIgnoreCase)
                    && tokens[1].Equals("DATABASE", StringComparison.OrdinalIgnoreCase)
                )
                || (
                    first.Equals("DROP", StringComparison.OrdinalIgnoreCase)
                    && tokens[1].Equals("DATABASE", StringComparison.OrdinalIgnoreCase)
                )
                || (
                    first.Equals("ALTER", StringComparison.OrdinalIgnoreCase)
                    && tokens[1].Equals("SYSTEM", StringComparison.OrdinalIgnoreCase)
                )
            )
        )
        {
            return true;
        }

        // CREATE [UNIQUE] INDEX CONCURRENTLY ...
        if (
            first.Equals("CREATE", StringComparison.OrdinalIgnoreCase)
            && (
                (
                    tokens.Count >= 3
                    && tokens[1].Equals("INDEX", StringComparison.OrdinalIgnoreCase)
                    && tokens[2].Equals("CONCURRENTLY", StringComparison.OrdinalIgnoreCase)
                )
                || (
                    tokens.Count >= 4
                    && tokens[1].Equals("UNIQUE", StringComparison.OrdinalIgnoreCase)
                    && tokens[2].Equals("INDEX", StringComparison.OrdinalIgnoreCase)
                    && tokens[3].Equals("CONCURRENTLY", StringComparison.OrdinalIgnoreCase)
                )
            )
        )
        {
            return true;
        }

        // DROP INDEX CONCURRENTLY ...
        if (
            first.Equals("DROP", StringComparison.OrdinalIgnoreCase)
            && tokens.Count >= 3
            && tokens[1].Equals("INDEX", StringComparison.OrdinalIgnoreCase)
            && tokens[2].Equals("CONCURRENTLY", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        // REFRESH MATERIALIZED VIEW CONCURRENTLY ...
        if (
            first.Equals("REFRESH", StringComparison.OrdinalIgnoreCase)
            && tokens.Count >= 4
            && tokens[1].Equals("MATERIALIZED", StringComparison.OrdinalIgnoreCase)
            && tokens[2].Equals("VIEW", StringComparison.OrdinalIgnoreCase)
            && tokens[3].Equals("CONCURRENTLY", StringComparison.OrdinalIgnoreCase)
        )
        {
            return true;
        }

        // REINDEX [(...)] {INDEX|TABLE|SCHEMA|DATABASE|SYSTEM} CONCURRENTLY ...
        if (
            first.Equals("REINDEX", StringComparison.OrdinalIgnoreCase)
            && tokens.Skip(1).Any(t => t.Equals("CONCURRENTLY", StringComparison.OrdinalIgnoreCase))
        )
        {
            return true;
        }

        return false;
    }

    private static List<string> ReadLeadingSqlKeywords(string sql, int maxTokens)
    {
        var tokens = new List<string>(maxTokens);
        var i = 0;
        var len = sql.Length;

        while (i < len && tokens.Count < maxTokens)
        {
            // Skip whitespace and SQL comments (-- line comments and /* ... */ nested block comments)
            while (i < len)
            {
                if (char.IsWhiteSpace(sql[i]))
                {
                    i++;
                    continue;
                }

                if (i + 1 < len && sql[i] == '-' && sql[i + 1] == '-')
                {
                    i += 2;
                    while (i < len && sql[i] != '\n' && sql[i] != '\r')
                    {
                        i++;
                    }
                    continue;
                }

                if (i + 1 < len && sql[i] == '/' && sql[i + 1] == '*')
                {
                    i += 2;
                    var depth = 1;
                    while (i < len && depth > 0)
                    {
                        if (i + 1 < len && sql[i] == '/' && sql[i + 1] == '*')
                        {
                            depth++;
                            i += 2;
                        }
                        else if (i + 1 < len && sql[i] == '*' && sql[i + 1] == '/')
                        {
                            depth--;
                            i += 2;
                        }
                        else
                        {
                            i++;
                        }
                    }
                    continue;
                }

                break;
            }

            if (i >= len)
                break;

            // Skip optional parenthesized option list (e.g., REINDEX (VERBOSE) TABLE CONCURRENTLY)
            if (sql[i] == '(')
            {
                var parenDepth = 1;
                i++;
                while (i < len && parenDepth > 0)
                {
                    if (sql[i] == '(')
                        parenDepth++;
                    else if (sql[i] == ')')
                        parenDepth--;
                    i++;
                }
                continue;
            }

            if (!char.IsLetter(sql[i]) && sql[i] != '_')
            {
                break;
            }

            var start = i;
            while (i < len && (char.IsLetterOrDigit(sql[i]) || sql[i] == '_'))
            {
                i++;
            }

            tokens.Add(sql[start..i]);
        }

        return tokens;
    }
}
