using System.Data;
using System.Data.Common;
using Core.Application.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.RowLevelSecurity.Interception;

/// <summary>
/// Evaluates command interception eligibility and binds the current ambient Row-Level Security
/// session context onto active transactions or connections before command execution.
/// </summary>
internal sealed class RlsCommandContextBinder
{
    private readonly IRlsContextAccessor _contextAccessor;
    private readonly RlsSessionStateTracker _tracker;
    private readonly IOptions<RowLevelSecurityOptions> _options;
    private readonly RlsAmbientTransactionManager _ambientTransactions;

    public RlsCommandContextBinder(
        IRlsContextAccessor contextAccessor,
        RlsSessionStateTracker tracker,
        IOptions<RowLevelSecurityOptions> options,
        RlsAmbientTransactionManager ambientTransactions
    )
    {
        _contextAccessor = contextAccessor;
        _tracker = tracker;
        _options = options;
        _ambientTransactions = ambientTransactions;
    }

    public void EnsureContext(DbCommand command, DbContext? context)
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
                if (command.Transaction.Connection is null)
                {
                    return;
                }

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

    public async Task EnsureContextAsync(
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
                if (command.Transaction.Connection is null)
                {
                    return;
                }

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
