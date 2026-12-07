using System.Data.Common;
using Core.Application.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Scoped <see cref="DbTransactionInterceptor"/> that stamps transaction-local PostgreSQL RLS
/// session GUCs (<c>set_config(..., true)</c>) immediately after <c>BEGIN</c>, avoiding extra
/// round-trips on subsequent statements within the same transaction while remaining 100% safe
/// under Supavisor Transaction Mode (<c>:6543</c>).
/// </summary>
public sealed class RlsDbTransactionInterceptor : DbTransactionInterceptor
{
    private readonly IRlsContextAccessor _contextAccessor;
    private readonly RlsSessionStateTracker _tracker;
    private readonly IOptions<RowLevelSecurityOptions> _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="RlsDbTransactionInterceptor"/> class.
    /// </summary>
    public RlsDbTransactionInterceptor(
        IRlsContextAccessor contextAccessor,
        RlsSessionStateTracker tracker,
        IOptions<RowLevelSecurityOptions> options
    )
    {
        _contextAccessor = contextAccessor
            ?? throw new ArgumentNullException(nameof(contextAccessor));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <inheritdoc />
    public override DbTransaction TransactionStarted(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result
    )
    {
        if (_options.Value.IsActive && !RlsProviderSqlAdapter.IsReentrancyActive)
        {
            var provider = RlsProviderSqlAdapter.ResolveProvider(connection, eventData.Context);
            if (provider == DatabaseProvider.PostgreSql)
            {
                var snapshot = _contextAccessor.Capture();
                var fingerprint = snapshot.ComputeFingerprint();
                RlsProviderSqlAdapter.ApplyContext(connection, result, provider.Value, snapshot);
                _tracker.MarkTransactionStamped(result, fingerprint);
            }
            else if (provider is DatabaseProvider.SqlServer or DatabaseProvider.Oracle)
            {
                var snapshot = _contextAccessor.Capture();
                var fingerprint = snapshot.ComputeFingerprint();
                if (!_tracker.IsConnectionStamped(connection, fingerprint))
                {
                    RlsProviderSqlAdapter.ApplyContext(
                        connection,
                        result,
                        provider.Value,
                        snapshot
                    );
                    _tracker.MarkConnectionStamped(connection, fingerprint);
                }
            }
        }

        return base.TransactionStarted(connection, eventData, result);
    }

    /// <inheritdoc />
    public override async ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default
    )
    {
        if (_options.Value.IsActive && !RlsProviderSqlAdapter.IsReentrancyActive)
        {
            var provider = RlsProviderSqlAdapter.ResolveProvider(connection, eventData.Context);
            if (provider == DatabaseProvider.PostgreSql)
            {
                var snapshot = _contextAccessor.Capture();
                var fingerprint = snapshot.ComputeFingerprint();
                await RlsProviderSqlAdapter.ApplyContextAsync(
                    connection,
                    result,
                    provider.Value,
                    snapshot,
                    cancellationToken
                );
                _tracker.MarkTransactionStamped(result, fingerprint);
            }
            else if (provider is DatabaseProvider.SqlServer or DatabaseProvider.Oracle)
            {
                var snapshot = _contextAccessor.Capture();
                var fingerprint = snapshot.ComputeFingerprint();
                if (!_tracker.IsConnectionStamped(connection, fingerprint))
                {
                    await RlsProviderSqlAdapter.ApplyContextAsync(
                        connection,
                        result,
                        provider.Value,
                        snapshot,
                        cancellationToken
                    );
                    _tracker.MarkConnectionStamped(connection, fingerprint);
                }
            }
        }

        return await base.TransactionStartedAsync(connection, eventData, result, cancellationToken);
    }

    /// <inheritdoc />
    public override void TransactionCommitted(
        DbTransaction transaction,
        TransactionEndEventData eventData
    )
    {
        _tracker.ClearTransaction(transaction);
        base.TransactionCommitted(transaction, eventData);
    }

    /// <inheritdoc />
    public override Task TransactionCommittedAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        _tracker.ClearTransaction(transaction);
        return base.TransactionCommittedAsync(transaction, eventData, cancellationToken);
    }

    /// <inheritdoc />
    public override void TransactionRolledBack(
        DbTransaction transaction,
        TransactionEndEventData eventData
    )
    {
        _tracker.ClearTransaction(transaction);
        base.TransactionRolledBack(transaction, eventData);
    }

    /// <inheritdoc />
    public override Task TransactionRolledBackAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        _tracker.ClearTransaction(transaction);
        return base.TransactionRolledBackAsync(transaction, eventData, cancellationToken);
    }

    /// <inheritdoc />
    public override void RolledBackToSavepoint(
        DbTransaction transaction,
        TransactionEventData eventData
    )
    {
        _tracker.ClearTransaction(transaction);
        base.RolledBackToSavepoint(transaction, eventData);
    }

    /// <inheritdoc />
    public override Task RolledBackToSavepointAsync(
        DbTransaction transaction,
        TransactionEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        _tracker.ClearTransaction(transaction);
        return base.RolledBackToSavepointAsync(transaction, eventData, cancellationToken);
    }

    /// <inheritdoc />
    public override void TransactionFailed(
        DbTransaction transaction,
        TransactionErrorEventData eventData
    )
    {
        _tracker.ClearTransaction(transaction);
        base.TransactionFailed(transaction, eventData);
    }

    /// <inheritdoc />
    public override Task TransactionFailedAsync(
        DbTransaction transaction,
        TransactionErrorEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        _tracker.ClearTransaction(transaction);
        return base.TransactionFailedAsync(transaction, eventData, cancellationToken);
    }
}
