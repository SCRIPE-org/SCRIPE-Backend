using System.Data;
using System.Data.Common;
using Core.Application.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity.Interception;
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
/// lightweight ADO.NET <see cref="DbTransaction"/> with <c>set_config(..., true)</c> via
/// <see cref="RlsAmbientTransactionManager"/>. Commands already inside an explicit transaction pay
/// zero round-trips unless the ambient RLS fingerprint changed mid-transaction.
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
    private readonly RlsAmbientTransactionManager _ambientTransactions;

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
        _contextAccessor = contextAccessor
            ?? throw new ArgumentNullException(nameof(contextAccessor));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _ambientTransactions = new RlsAmbientTransactionManager(
            _tracker,
            logger ?? throw new ArgumentNullException(nameof(logger))
        );
    }

    /// <inheritdoc />
    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result
    )
    {
        if (!result.HasResult)
            EnsureCommandContext(command, eventData.Context);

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
            await EnsureCommandContextAsync(command, eventData.Context, cancellationToken);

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
            EnsureCommandContext(command, eventData.Context);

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
            await EnsureCommandContextAsync(command, eventData.Context, cancellationToken);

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
            EnsureCommandContext(command, eventData.Context);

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
            await EnsureCommandContextAsync(command, eventData.Context, cancellationToken);

        return await base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult> DataReaderClosingAsync(
        DbCommand command,
        DataReaderClosingEventData eventData,
        InterceptionResult result
    )
    {
        await _ambientTransactions.CompleteReaderAsync(command, eventData.DataReader);
        return await base.DataReaderClosingAsync(command, eventData, result);
    }

    /// <inheritdoc />
    public override InterceptionResult DataReaderDisposing(
        DbCommand command,
        DataReaderDisposingEventData eventData,
        InterceptionResult result
    )
    {
        _ambientTransactions.CompleteReader(command, eventData.DataReader);
        return base.DataReaderDisposing(command, eventData, result);
    }

    /// <inheritdoc />
    public override object? ScalarExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result
    )
    {
        _ambientTransactions.Complete(command);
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
            await _ambientTransactions.AbortAsync(command);
        else
            await _ambientTransactions.CompleteAsync(command, cancellationToken);

        return await base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override int NonQueryExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result
    )
    {
        _ambientTransactions.Complete(command);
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
            await _ambientTransactions.AbortAsync(command);
        else
            await _ambientTransactions.CompleteAsync(command, cancellationToken);

        return await base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override void CommandFailed(DbCommand command, CommandErrorEventData eventData)
    {
        _ambientTransactions.Abort(command);
        base.CommandFailed(command, eventData);
    }

    /// <inheritdoc />
    public override async Task CommandFailedAsync(
        DbCommand command,
        CommandErrorEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        await _ambientTransactions.AbortAsync(command);
        await base.CommandFailedAsync(command, eventData, cancellationToken);
    }

    /// <inheritdoc />
    public override void CommandCanceled(DbCommand command, CommandEndEventData eventData)
    {
        _ambientTransactions.Abort(command);
        base.CommandCanceled(command, eventData);
    }

    /// <inheritdoc />
    public override async Task CommandCanceledAsync(
        DbCommand command,
        CommandEndEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        await _ambientTransactions.AbortAsync(command);
        await base.CommandCanceledAsync(command, eventData, cancellationToken);
    }

    internal static bool CannotWrapInPostgreSqlTransaction(string? commandText) =>
        RlsSqlTransactionSafetyClassifier.CannotWrapInPostgreSqlTransaction(commandText);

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

            if (
                RlsSqlTransactionSafetyClassifier.CannotWrapInPostgreSqlTransaction(
                    command.CommandText
                )
            )
                return;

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

            _ambientTransactions.EnlistOrBegin(
                command,
                connection,
                provider,
                snapshot,
                fingerprint
            );
            return;
        }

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

            if (
                RlsSqlTransactionSafetyClassifier.CannotWrapInPostgreSqlTransaction(
                    command.CommandText
                )
            )
                return;

            cancellationToken.ThrowIfCancellationRequested();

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

            await _ambientTransactions.EnlistOrBeginAsync(
                command,
                connection,
                provider,
                snapshot,
                fingerprint,
                cancellationToken
            );
            return;
        }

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
}
