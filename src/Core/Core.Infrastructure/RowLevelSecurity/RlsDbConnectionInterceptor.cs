using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Reflection;
using Core.Application.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Scoped <see cref="DbConnectionInterceptor"/> managing connection-scoped RLS session context
/// for SQL Server (<c>sp_set_session_context</c>) and Oracle (<c>SCRIPE_RLS_PKG</c>).
/// Stamps context on <c>ConnectionOpened</c> and unconditionally clears context on
/// <c>ConnectionClosing</c> to guarantee zero pooled-connection cross-tenant bleed.
/// Intentionally a no-op on PostgreSQL because PostgreSQL uses strictly transaction-local
/// <c>set_config(..., true)</c> for Supavisor Transaction Mode (<c>:6543</c>) safety.
/// </summary>
public sealed class RlsDbConnectionInterceptor : DbConnectionInterceptor
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo?> InnerConnectionPropCache =
        new();
    private static readonly ConcurrentDictionary<Type, PropertyInfo?> HasLocalTxPropCache = new();

    private readonly IRlsContextAccessor _contextAccessor;
    private readonly RlsSessionStateTracker _tracker;
    private readonly IOptions<RowLevelSecurityOptions> _options;
    private readonly ILogger<RlsDbConnectionInterceptor> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RlsDbConnectionInterceptor"/> class.
    /// </summary>
    public RlsDbConnectionInterceptor(
        IRlsContextAccessor contextAccessor,
        RlsSessionStateTracker tracker,
        IOptions<RowLevelSecurityOptions> options,
        ILogger<RlsDbConnectionInterceptor> logger
    )
    {
        _contextAccessor = contextAccessor ?? throw new ArgumentNullException(nameof(contextAccessor));
        _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public override void ConnectionOpened(
        DbConnection connection,
        ConnectionEndEventData eventData
    )
    {
        if (_options.Value.IsActive && !RlsProviderSqlAdapter.IsReentrancyActive)
        {
            var provider = RlsProviderSqlAdapter.ResolveProvider(connection, eventData.Context);
            if (provider is DatabaseProvider.SqlServer or DatabaseProvider.Oracle)
            {
                var snapshot = _contextAccessor.Capture();
                var fingerprint = snapshot.ComputeFingerprint();
                RlsProviderSqlAdapter.ApplyContext(
                    connection,
                    transaction: null,
                    provider.Value,
                    snapshot
                );
                _tracker.MarkConnectionStamped(connection, fingerprint);
            }
        }

        base.ConnectionOpened(connection, eventData);
    }

    /// <inheritdoc />
    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        if (_options.Value.IsActive && !RlsProviderSqlAdapter.IsReentrancyActive)
        {
            var provider = RlsProviderSqlAdapter.ResolveProvider(connection, eventData.Context);
            if (provider is DatabaseProvider.SqlServer or DatabaseProvider.Oracle)
            {
                var snapshot = _contextAccessor.Capture();
                var fingerprint = snapshot.ComputeFingerprint();
                await RlsProviderSqlAdapter.ApplyContextAsync(
                    connection,
                    transaction: null,
                    provider.Value,
                    snapshot,
                    cancellationToken
                );
                _tracker.MarkConnectionStamped(connection, fingerprint);
            }
        }

        await base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }

    /// <inheritdoc />
    public override InterceptionResult ConnectionClosing(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result
    )
    {
        _tracker.ClearConnection(connection);

        if (
            _options.Value.IsActive
            && !RlsProviderSqlAdapter.IsReentrancyActive
            && connection.State == ConnectionState.Open
        )
        {
            var provider = RlsProviderSqlAdapter.ResolveProvider(connection, eventData.Context);
            if (provider is DatabaseProvider.SqlServer or DatabaseProvider.Oracle)
            {
                if (HasActiveLocalTransaction(connection, eventData.Context))
                {
                    _logger.LogDebug(
                        "Skipping {Provider} RLS session context clear during ConnectionClosing because an active local transaction is present.",
                        provider.Value
                    );
                }
                else
                {
                    try
                    {
                        RlsProviderSqlAdapter.ClearContext(connection, provider.Value);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Failed to clear {Provider} RLS session context prior to connection close.",
                            provider.Value
                        );
                    }
                }
            }
        }

        return base.ConnectionClosing(connection, eventData, result);
    }

    /// <inheritdoc />
    public override async ValueTask<InterceptionResult> ConnectionClosingAsync(
        DbConnection connection,
        ConnectionEventData eventData,
        InterceptionResult result
    )
    {
        _tracker.ClearConnection(connection);

        if (
            _options.Value.IsActive
            && !RlsProviderSqlAdapter.IsReentrancyActive
            && connection.State == ConnectionState.Open
        )
        {
            var provider = RlsProviderSqlAdapter.ResolveProvider(connection, eventData.Context);
            if (provider is DatabaseProvider.SqlServer or DatabaseProvider.Oracle)
            {
                if (HasActiveLocalTransaction(connection, eventData.Context))
                {
                    _logger.LogDebug(
                        "Skipping {Provider} RLS session context clear during ConnectionClosingAsync because an active local transaction is present.",
                        provider.Value
                    );
                }
                else
                {
                    try
                    {
                        // Always pass CancellationToken.None so cancelled requests still sanitize pooled connections.
                        await RlsProviderSqlAdapter.ClearContextAsync(
                            connection,
                            provider.Value,
                            CancellationToken.None
                        );
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Failed to clear {Provider} RLS session context prior to async connection close.",
                            provider.Value
                        );
                    }
                }
            }
        }

        return await base.ConnectionClosingAsync(connection, eventData, result);
    }

    internal static bool HasActiveLocalTransaction(DbConnection connection, DbContext? context)
    {
        if (context?.Database.CurrentTransaction is not null)
        {
            return true;
        }

        var ambient = System.Transactions.Transaction.Current;
        if (
            ambient is not null
            && ambient.TransactionInformation.Status != System.Transactions.TransactionStatus.Active
        )
        {
            return true;
        }

        try
        {
            var innerProp = InnerConnectionPropCache.GetOrAdd(
                connection.GetType(),
                static t =>
                    t.GetProperty(
                        "InnerConnection",
                        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
                    )
            );

            var inner = innerProp?.GetValue(connection);
            if (inner is not null)
            {
                var hasLocalTxProp = HasLocalTxPropCache.GetOrAdd(
                    inner.GetType(),
                    static t =>
                        t.GetProperty(
                            "HasLocalTransaction",
                            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
                        )
                );

                if (hasLocalTxProp?.GetValue(inner) is true)
                {
                    return true;
                }
            }
        }
        catch
        {
            // Ignore provider-specific reflection misses; caller proceeds with normal cleanup.
        }

        return false;
    }
}
