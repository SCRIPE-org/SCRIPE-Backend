using System.Data.Common;
using Core.Application.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Interception;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Scoped <see cref="DbCommandInterceptor"/> ensuring every relational SQL statement executes
/// under an up-to-date Row-Level Security context without ever rewriting <see cref="DbCommand.CommandText"/>.
/// Delegates context binding to <see cref="RlsCommandContextBinder"/> and PostgreSQL ambient
/// transaction leases to <see cref="RlsAmbientTransactionManager"/>.
/// </summary>
public sealed class RlsDbCommandInterceptor : DbCommandInterceptor
{
    private readonly RlsAmbientTransactionManager _ambientTransactions;
    private readonly RlsCommandContextBinder _contextBinder;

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
        ArgumentNullException.ThrowIfNull(contextAccessor);
        ArgumentNullException.ThrowIfNull(tracker);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _ambientTransactions = new RlsAmbientTransactionManager(tracker, logger);
        _contextBinder = new RlsCommandContextBinder(
            contextAccessor,
            tracker,
            options,
            _ambientTransactions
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
            _contextBinder.EnsureContext(command, eventData.Context);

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
            await _contextBinder.EnsureContextAsync(command, eventData.Context, cancellationToken);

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
            _contextBinder.EnsureContext(command, eventData.Context);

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
            await _contextBinder.EnsureContextAsync(command, eventData.Context, cancellationToken);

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
            _contextBinder.EnsureContext(command, eventData.Context);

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
            await _contextBinder.EnsureContextAsync(command, eventData.Context, cancellationToken);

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
}
