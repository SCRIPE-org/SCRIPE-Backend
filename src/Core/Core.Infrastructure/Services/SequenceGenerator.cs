using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Services;

/// <summary>
/// Durable multi-database atomic sequence generator supporting tenant partitioning,
/// <see cref="SequenceResetPeriod.None"/> and <see cref="SequenceResetPeriod.Yearly"/> buckets,
/// minimum floor seeding, and formatted token expansion.
/// </summary>
public sealed partial class SequenceGenerator : ISequenceGenerator
{
    private const int OracleUniqueConstraintErrorNumber = 1;

    private readonly IServiceScopeFactory? _scopeFactory;
    private readonly ICacheService? _cache;
    private readonly IDistributedLock? _lock;
    private readonly SemaphoreSlim _inMemoryLock = new(1, 1);

    /// <summary>
    /// Initializes the durable database-backed sequence generator used in runtime DI composition.
    /// </summary>
    [ActivatorUtilitiesConstructor]
    public SequenceGenerator(
        IServiceScopeFactory scopeFactory,
        ICacheService? cache = null,
        IDistributedLock? distributedLock = null
    )
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _cache = cache;
        _lock = distributedLock;
    }

    /// <summary>
    /// Initializes an isolated cache-backed sequence generator for standalone unit tests
    /// without a database container.
    /// </summary>
    public SequenceGenerator(ICacheService cache, IDistributedLock distributedLock)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _lock = distributedLock ?? throw new ArgumentNullException(nameof(distributedLock));
    }

    private sealed record SequenceCounterState(long Value);

    private sealed record SequenceTableMetadata(
        string? Schema,
        string Table,
        IProperty IdProperty,
        string IdColumn,
        IProperty TenantIdProperty,
        string TenantIdColumn,
        IProperty SequenceKeyProperty,
        string SequenceKeyColumn,
        IProperty PeriodKeyProperty,
        string PeriodKeyColumn,
        IProperty LastNumberProperty,
        string LastNumberColumn,
        IProperty UpdatedAtUtcProperty,
        string UpdatedAtUtcColumn
    );

    /// <inheritdoc />
    public Task<string> NextAsync(
        string sequenceKey,
        string pattern,
        CancellationToken ct = default
    ) => NextAsync(Guid.Empty, sequenceKey, pattern, SequenceResetPeriod.Yearly, ct);

    /// <inheritdoc />
    public async Task<string> NextAsync(
        Guid tenantId,
        string sequenceKey,
        string pattern,
        SequenceResetPeriod resetPeriod = SequenceResetPeriod.Yearly,
        CancellationToken ct = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sequenceKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);

        var normalizedKey = sequenceKey.Trim();
        var utcNow = DateTime.UtcNow;
        var periodKey = ResolvePeriodKey(resetPeriod, utcNow);

        long nextVal;
        if (_scopeFactory is not null)
        {
            nextVal = await IncrementDurableAsync(tenantId, normalizedKey, periodKey, utcNow, ct);
        }
        else if (_cache is not null && _lock is not null)
        {
            nextVal = await IncrementFallbackCacheAsync(tenantId, normalizedKey, periodKey, ct);
        }
        else
        {
            throw new InvalidOperationException(
                "SequenceGenerator requires IServiceScopeFactory for durable sequence allocation."
            );
        }

        return FormatSequence(pattern, nextVal, utcNow);
    }

    /// <inheritdoc />
    public async Task EnsureFloorAsync(
        Guid tenantId,
        string sequenceKey,
        long minValue,
        SequenceResetPeriod resetPeriod = SequenceResetPeriod.None,
        CancellationToken ct = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sequenceKey);
        if (minValue <= 0)
        {
            return;
        }

        var normalizedKey = sequenceKey.Trim();
        var utcNow = DateTime.UtcNow;
        var periodKey = ResolvePeriodKey(resetPeriod, utcNow);

        if (_scopeFactory is not null)
        {
            await EnsureFloorDurableAsync(tenantId, normalizedKey, periodKey, minValue, utcNow, ct);
            return;
        }

        if (_cache is not null && _lock is not null)
        {
            var cacheScope =
                tenantId == Guid.Empty ? normalizedKey : $"{tenantId:N}:{normalizedKey}";
            var lockKey = $"seq-lock:{cacheScope}:{periodKey}";
            var cacheKey = $"seq-val:{cacheScope}:{periodKey}";

            await using var handle = await _lock.AcquireAsync(
                lockKey,
                TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(5),
                ct
            );
            var current = await _cache.GetAsync<SequenceCounterState>(cacheKey, ct);
            if ((current?.Value ?? 0L) < minValue)
            {
                await _cache.SetAsync(
                    cacheKey,
                    new SequenceCounterState(minValue),
                    TimeSpan.FromDays(400),
                    ct
                );
            }
        }
    }

    private async Task<long> IncrementFallbackCacheAsync(
        Guid tenantId,
        string sequenceKey,
        string periodKey,
        CancellationToken ct
    )
    {
        var cacheScope = tenantId == Guid.Empty ? sequenceKey : $"{tenantId:N}:{sequenceKey}";
        var lockKey =
            tenantId == Guid.Empty && periodKey != "ALL"
                ? $"seq-lock:{sequenceKey}"
                : $"seq-lock:{cacheScope}:{periodKey}";
        var cacheKey = $"seq-val:{cacheScope}:{periodKey}";

        await using var handle = await _lock!.AcquireAsync(
            lockKey,
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(5),
            ct
        );

        var current = await _cache!.GetAsync<SequenceCounterState>(cacheKey, ct);
        var nextVal = (current?.Value ?? 0L) + 1L;
        await _cache.SetAsync(
            cacheKey,
            new SequenceCounterState(nextVal),
            TimeSpan.FromDays(400),
            ct
        );
        return nextVal;
    }

    private async Task<long> IncrementDurableAsync(
        Guid tenantId,
        string sequenceKey,
        string periodKey,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        await using var scope = _scopeFactory!.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CoreDbContext>();

        if (!db.Database.IsRelational())
        {
            await _inMemoryLock.WaitAsync(ct);
            try
            {
                var existing = await db.CoreSequenceCounters.FirstOrDefaultAsync(
                    c =>
                        c.TenantId == tenantId
                        && c.SequenceKey == sequenceKey
                        && c.PeriodKey == periodKey,
                    ct
                );

                if (existing is null)
                {
                    existing = new CoreSequenceCounter
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        SequenceKey = sequenceKey,
                        PeriodKey = periodKey,
                        LastNumber = 1,
                        UpdatedAtUtc = utcNow,
                    };
                    db.CoreSequenceCounters.Add(existing);
                }
                else
                {
                    existing.LastNumber += 1;
                    existing.UpdatedAtUtc = utcNow;
                }

                await db.SaveChangesAsync(ct);
                return existing.LastNumber;
            }
            finally
            {
                _inMemoryLock.Release();
            }
        }

        var providerName = db.Database.ProviderName ?? string.Empty;
        var meta = ResolveTableMetadata(db);
        var rlsSnapshot = CaptureRlsSnapshotIfEnabled(scope.ServiceProvider);
        var rlsTracker = scope.ServiceProvider.GetService<RlsSessionStateTracker>();

        async Task<long> ExecuteCoreAsync()
        {
            var connection = db.Database.GetDbConnection();
            var shouldClose = connection.State != ConnectionState.Open;
            if (shouldClose)
            {
                await db.Database.OpenConnectionAsync(ct);
            }

            try
            {
                if (providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
                {
                    return await IncrementPostgreSqlAsync(
                        db,
                        connection,
                        meta,
                        tenantId,
                        sequenceKey,
                        periodKey,
                        utcNow,
                        rlsSnapshot,
                        rlsTracker,
                        ct
                    );
                }

                if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
                {
                    return await IncrementSqlServerAsync(
                        db,
                        connection,
                        meta,
                        tenantId,
                        sequenceKey,
                        periodKey,
                        utcNow,
                        rlsSnapshot,
                        rlsTracker,
                        ct
                    );
                }

                if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
                {
                    return await IncrementOracleAsync(
                        db,
                        connection,
                        meta,
                        tenantId,
                        sequenceKey,
                        periodKey,
                        utcNow,
                        rlsSnapshot,
                        rlsTracker,
                        ct
                    );
                }

                throw new NotSupportedException(
                    $"Database provider '{providerName}' is not supported by SequenceGenerator."
                );
            }
            finally
            {
                if (shouldClose)
                {
                    await db.Database.CloseConnectionAsync();
                }
            }
        }

        if (
            db.Database.CurrentTransaction is not null
            || System.Transactions.Transaction.Current is not null
        )
        {
            return await ExecuteCoreAsync();
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(ExecuteCoreAsync);
    }

    private async Task EnsureFloorDurableAsync(
        Guid tenantId,
        string sequenceKey,
        string periodKey,
        long minValue,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        await using var scope = _scopeFactory!.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CoreDbContext>();

        if (!db.Database.IsRelational())
        {
            await _inMemoryLock.WaitAsync(ct);
            try
            {
                var existing = await db.CoreSequenceCounters.FirstOrDefaultAsync(
                    c =>
                        c.TenantId == tenantId
                        && c.SequenceKey == sequenceKey
                        && c.PeriodKey == periodKey,
                    ct
                );

                if (existing is null)
                {
                    db.CoreSequenceCounters.Add(
                        new CoreSequenceCounter
                        {
                            Id = Guid.NewGuid(),
                            TenantId = tenantId,
                            SequenceKey = sequenceKey,
                            PeriodKey = periodKey,
                            LastNumber = minValue,
                            UpdatedAtUtc = utcNow,
                        }
                    );
                    await db.SaveChangesAsync(ct);
                }
                else if (existing.LastNumber < minValue)
                {
                    existing.LastNumber = minValue;
                    existing.UpdatedAtUtc = utcNow;
                    await db.SaveChangesAsync(ct);
                }
            }
            finally
            {
                _inMemoryLock.Release();
            }

            return;
        }

        var providerName = db.Database.ProviderName ?? string.Empty;
        var meta = ResolveTableMetadata(db);
        var rlsSnapshot = CaptureRlsSnapshotIfEnabled(scope.ServiceProvider);
        var rlsTracker = scope.ServiceProvider.GetService<RlsSessionStateTracker>();

        async Task ExecuteCoreAsync()
        {
            var connection = db.Database.GetDbConnection();
            var shouldClose = connection.State != ConnectionState.Open;
            if (shouldClose)
            {
                await db.Database.OpenConnectionAsync(ct);
            }

            try
            {
                if (providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
                {
                    await EnsureFloorPostgreSqlAsync(
                        db,
                        connection,
                        meta,
                        tenantId,
                        sequenceKey,
                        periodKey,
                        minValue,
                        utcNow,
                        rlsSnapshot,
                        rlsTracker,
                        ct
                    );
                    return;
                }

                if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
                {
                    await EnsureFloorSqlServerAsync(
                        db,
                        connection,
                        meta,
                        tenantId,
                        sequenceKey,
                        periodKey,
                        minValue,
                        utcNow,
                        rlsSnapshot,
                        rlsTracker,
                        ct
                    );
                    return;
                }

                if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
                {
                    await EnsureFloorOracleAsync(
                        db,
                        connection,
                        meta,
                        tenantId,
                        sequenceKey,
                        periodKey,
                        minValue,
                        utcNow,
                        rlsSnapshot,
                        rlsTracker,
                        ct
                    );
                    return;
                }

                throw new NotSupportedException(
                    $"Database provider '{providerName}' is not supported by SequenceGenerator."
                );
            }
            finally
            {
                if (shouldClose)
                {
                    await db.Database.CloseConnectionAsync();
                }
            }
        }

        if (
            db.Database.CurrentTransaction is not null
            || System.Transactions.Transaction.Current is not null
        )
        {
            await ExecuteCoreAsync();
            return;
        }

        await db.Database.CreateExecutionStrategy().ExecuteAsync(ExecuteCoreAsync);
    }

    private static async Task<long> IncrementPostgreSqlAsync(
        CoreDbContext db,
        DbConnection connection,
        SequenceTableMetadata meta,
        Guid tenantId,
        string sequenceKey,
        string periodKey,
        DateTime utcNow,
        RlsSessionContextSnapshot? rlsSnapshot,
        RlsSessionStateTracker? rlsTracker,
        CancellationToken ct
    )
    {
        var qualifiedTable = FormatQualifiedTable(
            meta.Schema,
            meta.Table,
            DatabaseProvider.PostgreSql
        );
        var idCol = QuotePg(meta.IdColumn);
        var tenantCol = QuotePg(meta.TenantIdColumn);
        var seqCol = QuotePg(meta.SequenceKeyColumn);
        var periodCol = QuotePg(meta.PeriodKeyColumn);
        var lastCol = QuotePg(meta.LastNumberColumn);
        var updatedCol = QuotePg(meta.UpdatedAtUtcColumn);

        var sql = $"""
            INSERT INTO {qualifiedTable} ({idCol}, {tenantCol}, {seqCol}, {periodCol}, {lastCol}, {updatedCol})
            VALUES (@p0, @p1, @p2, @p3, 1, @p4)
            ON CONFLICT ({tenantCol}, {seqCol}, {periodCol})
            DO UPDATE SET {lastCol} = {qualifiedTable}.{lastCol} + 1, {updatedCol} = @p4
            RETURNING {lastCol};
            """;

        var existingTx = db.Database.CurrentTransaction?.GetDbTransaction();
        var hasAmbientTx = System.Transactions.Transaction.Current is not null;
        DbTransaction? ownTx =
            existingTx is null && !hasAmbientTx && rlsSnapshot is not null
                ? await connection.BeginTransactionAsync(ct)
                : null;
        var activeTx = existingTx ?? ownTx;

        try
        {
            if (rlsSnapshot is not null)
            {
                var fingerprint = rlsSnapshot.ComputeFingerprint();
                if (
                    activeTx is null
                    || rlsTracker?.IsTransactionStamped(activeTx, fingerprint) != true
                )
                {
                    await RlsProviderSqlAdapter.ApplyContextAsync(
                        connection,
                        activeTx,
                        DatabaseProvider.PostgreSql,
                        rlsSnapshot,
                        ct
                    );
                    if (activeTx is not null)
                    {
                        rlsTracker?.MarkTransactionStamped(activeTx, fingerprint);
                    }
                }
            }

            await using var cmd = CreateCommand(db, connection, sql, activeTx);
            var mappingSource = db.GetService<IRelationalTypeMappingSource>();
            AddMappedParameter(cmd, mappingSource, "@p0", Guid.NewGuid(), meta.IdProperty);
            AddMappedParameter(cmd, mappingSource, "@p1", tenantId, meta.TenantIdProperty);
            AddMappedParameter(cmd, mappingSource, "@p2", sequenceKey, meta.SequenceKeyProperty);
            AddMappedParameter(cmd, mappingSource, "@p3", periodKey, meta.PeriodKeyProperty);
            AddMappedParameter(cmd, mappingSource, "@p4", utcNow, meta.UpdatedAtUtcProperty);

            var scalar = await cmd.ExecuteScalarAsync(ct);
            var nextVal = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);

            if (ownTx is not null)
            {
                await ownTx.CommitAsync(ct);
            }

            return nextVal;
        }
        catch
        {
            if (ownTx is not null)
            {
                await ownTx.RollbackAsync(CancellationToken.None);
            }
            throw;
        }
        finally
        {
            if (ownTx is not null)
            {
                await ownTx.DisposeAsync();
            }
        }
    }

    private static async Task EnsureFloorPostgreSqlAsync(
        CoreDbContext db,
        DbConnection connection,
        SequenceTableMetadata meta,
        Guid tenantId,
        string sequenceKey,
        string periodKey,
        long minValue,
        DateTime utcNow,
        RlsSessionContextSnapshot? rlsSnapshot,
        RlsSessionStateTracker? rlsTracker,
        CancellationToken ct
    )
    {
        var qualifiedTable = FormatQualifiedTable(
            meta.Schema,
            meta.Table,
            DatabaseProvider.PostgreSql
        );
        var idCol = QuotePg(meta.IdColumn);
        var tenantCol = QuotePg(meta.TenantIdColumn);
        var seqCol = QuotePg(meta.SequenceKeyColumn);
        var periodCol = QuotePg(meta.PeriodKeyColumn);
        var lastCol = QuotePg(meta.LastNumberColumn);
        var updatedCol = QuotePg(meta.UpdatedAtUtcColumn);

        var sql = $"""
            INSERT INTO {qualifiedTable} ({idCol}, {tenantCol}, {seqCol}, {periodCol}, {lastCol}, {updatedCol})
            VALUES (@p0, @p1, @p2, @p3, @p4, @p5)
            ON CONFLICT ({tenantCol}, {seqCol}, {periodCol})
            DO UPDATE SET {lastCol} = GREATEST({qualifiedTable}.{lastCol}, EXCLUDED.{lastCol}), {updatedCol} = @p5;
            """;

        var existingTx = db.Database.CurrentTransaction?.GetDbTransaction();
        var hasAmbientTx = System.Transactions.Transaction.Current is not null;
        DbTransaction? ownTx =
            existingTx is null && !hasAmbientTx && rlsSnapshot is not null
                ? await connection.BeginTransactionAsync(ct)
                : null;
        var activeTx = existingTx ?? ownTx;

        try
        {
            if (rlsSnapshot is not null)
            {
                var fingerprint = rlsSnapshot.ComputeFingerprint();
                if (
                    activeTx is null
                    || rlsTracker?.IsTransactionStamped(activeTx, fingerprint) != true
                )
                {
                    await RlsProviderSqlAdapter.ApplyContextAsync(
                        connection,
                        activeTx,
                        DatabaseProvider.PostgreSql,
                        rlsSnapshot,
                        ct
                    );
                    if (activeTx is not null)
                    {
                        rlsTracker?.MarkTransactionStamped(activeTx, fingerprint);
                    }
                }
            }

            await using var cmd = CreateCommand(db, connection, sql, activeTx);
            var mappingSource = db.GetService<IRelationalTypeMappingSource>();
            AddMappedParameter(cmd, mappingSource, "@p0", Guid.NewGuid(), meta.IdProperty);
            AddMappedParameter(cmd, mappingSource, "@p1", tenantId, meta.TenantIdProperty);
            AddMappedParameter(cmd, mappingSource, "@p2", sequenceKey, meta.SequenceKeyProperty);
            AddMappedParameter(cmd, mappingSource, "@p3", periodKey, meta.PeriodKeyProperty);
            AddMappedParameter(cmd, mappingSource, "@p4", minValue, meta.LastNumberProperty);
            AddMappedParameter(cmd, mappingSource, "@p5", utcNow, meta.UpdatedAtUtcProperty);

            await cmd.ExecuteNonQueryAsync(ct);

            if (ownTx is not null)
            {
                await ownTx.CommitAsync(ct);
            }
        }
        catch
        {
            if (ownTx is not null)
            {
                await ownTx.RollbackAsync(CancellationToken.None);
            }
            throw;
        }
        finally
        {
            if (ownTx is not null)
            {
                await ownTx.DisposeAsync();
            }
        }
    }

    private static async Task<long> IncrementSqlServerAsync(
        CoreDbContext db,
        DbConnection connection,
        SequenceTableMetadata meta,
        Guid tenantId,
        string sequenceKey,
        string periodKey,
        DateTime utcNow,
        RlsSessionContextSnapshot? rlsSnapshot,
        RlsSessionStateTracker? rlsTracker,
        CancellationToken ct
    )
    {
        var qualifiedTable = FormatQualifiedTable(
            meta.Schema,
            meta.Table,
            DatabaseProvider.SqlServer
        );
        var idCol = QuoteSqlServer(meta.IdColumn);
        var tenantCol = QuoteSqlServer(meta.TenantIdColumn);
        var seqCol = QuoteSqlServer(meta.SequenceKeyColumn);
        var periodCol = QuoteSqlServer(meta.PeriodKeyColumn);
        var lastCol = QuoteSqlServer(meta.LastNumberColumn);
        var updatedCol = QuoteSqlServer(meta.UpdatedAtUtcColumn);

        var sql = $"""
            MERGE {qualifiedTable} WITH (HOLDLOCK) AS [t]
            USING (SELECT @p0 AS [id], @p1 AS [tenant_id], @p2 AS [seq_key], @p3 AS [period_key], @p4 AS [updated_at]) AS [s]
            ON ([t].{tenantCol} = [s].[tenant_id] AND [t].{seqCol} = [s].[seq_key] AND [t].{periodCol} = [s].[period_key])
            WHEN MATCHED THEN
                UPDATE SET [t].{lastCol} = [t].{lastCol} + 1, [t].{updatedCol} = [s].[updated_at]
            WHEN NOT MATCHED THEN
                INSERT ({idCol}, {tenantCol}, {seqCol}, {periodCol}, {lastCol}, {updatedCol})
                VALUES ([s].[id], [s].[tenant_id], [s].[seq_key], [s].[period_key], 1, [s].[updated_at])
            OUTPUT INSERTED.{lastCol};
            """;

        if (rlsSnapshot is not null)
        {
            var fingerprint = rlsSnapshot.ComputeFingerprint();
            if (rlsTracker?.IsConnectionStamped(connection, fingerprint) != true)
            {
                await RlsProviderSqlAdapter.ApplyContextAsync(
                    connection,
                    db.Database.CurrentTransaction?.GetDbTransaction(),
                    DatabaseProvider.SqlServer,
                    rlsSnapshot,
                    ct
                );
                rlsTracker?.MarkConnectionStamped(connection, fingerprint);
            }
        }

        await using var cmd = CreateCommand(db, connection, sql);
        var mappingSource = db.GetService<IRelationalTypeMappingSource>();
        AddMappedParameter(cmd, mappingSource, "@p0", Guid.NewGuid(), meta.IdProperty);
        AddMappedParameter(cmd, mappingSource, "@p1", tenantId, meta.TenantIdProperty);
        AddMappedParameter(cmd, mappingSource, "@p2", sequenceKey, meta.SequenceKeyProperty);
        AddMappedParameter(cmd, mappingSource, "@p3", periodKey, meta.PeriodKeyProperty);
        AddMappedParameter(cmd, mappingSource, "@p4", utcNow, meta.UpdatedAtUtcProperty);

        var scalar = await cmd.ExecuteScalarAsync(ct);
        return Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
    }

    private static async Task EnsureFloorSqlServerAsync(
        CoreDbContext db,
        DbConnection connection,
        SequenceTableMetadata meta,
        Guid tenantId,
        string sequenceKey,
        string periodKey,
        long minValue,
        DateTime utcNow,
        RlsSessionContextSnapshot? rlsSnapshot,
        RlsSessionStateTracker? rlsTracker,
        CancellationToken ct
    )
    {
        var qualifiedTable = FormatQualifiedTable(
            meta.Schema,
            meta.Table,
            DatabaseProvider.SqlServer
        );
        var idCol = QuoteSqlServer(meta.IdColumn);
        var tenantCol = QuoteSqlServer(meta.TenantIdColumn);
        var seqCol = QuoteSqlServer(meta.SequenceKeyColumn);
        var periodCol = QuoteSqlServer(meta.PeriodKeyColumn);
        var lastCol = QuoteSqlServer(meta.LastNumberColumn);
        var updatedCol = QuoteSqlServer(meta.UpdatedAtUtcColumn);

        var sql = $"""
            MERGE {qualifiedTable} WITH (HOLDLOCK) AS [t]
            USING (SELECT @p0 AS [id], @p1 AS [tenant_id], @p2 AS [seq_key], @p3 AS [period_key], @p4 AS [min_val], @p5 AS [updated_at]) AS [s]
            ON ([t].{tenantCol} = [s].[tenant_id] AND [t].{seqCol} = [s].[seq_key] AND [t].{periodCol} = [s].[period_key])
            WHEN MATCHED THEN
                UPDATE SET
                    [t].{lastCol} = CASE WHEN [t].{lastCol} < [s].[min_val] THEN [s].[min_val] ELSE [t].{lastCol} END,
                    [t].{updatedCol} = [s].[updated_at]
            WHEN NOT MATCHED THEN
                INSERT ({idCol}, {tenantCol}, {seqCol}, {periodCol}, {lastCol}, {updatedCol})
                VALUES ([s].[id], [s].[tenant_id], [s].[seq_key], [s].[period_key], [s].[min_val], [s].[updated_at]);
            """;

        if (rlsSnapshot is not null)
        {
            var fingerprint = rlsSnapshot.ComputeFingerprint();
            if (rlsTracker?.IsConnectionStamped(connection, fingerprint) != true)
            {
                await RlsProviderSqlAdapter.ApplyContextAsync(
                    connection,
                    db.Database.CurrentTransaction?.GetDbTransaction(),
                    DatabaseProvider.SqlServer,
                    rlsSnapshot,
                    ct
                );
                rlsTracker?.MarkConnectionStamped(connection, fingerprint);
            }
        }

        await using var cmd = CreateCommand(db, connection, sql);
        var mappingSource = db.GetService<IRelationalTypeMappingSource>();
        AddMappedParameter(cmd, mappingSource, "@p0", Guid.NewGuid(), meta.IdProperty);
        AddMappedParameter(cmd, mappingSource, "@p1", tenantId, meta.TenantIdProperty);
        AddMappedParameter(cmd, mappingSource, "@p2", sequenceKey, meta.SequenceKeyProperty);
        AddMappedParameter(cmd, mappingSource, "@p3", periodKey, meta.PeriodKeyProperty);
        AddMappedParameter(cmd, mappingSource, "@p4", minValue, meta.LastNumberProperty);
        AddMappedParameter(cmd, mappingSource, "@p5", utcNow, meta.UpdatedAtUtcProperty);

        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static async Task<long> IncrementOracleAsync(
        CoreDbContext db,
        DbConnection connection,
        SequenceTableMetadata meta,
        Guid tenantId,
        string sequenceKey,
        string periodKey,
        DateTime utcNow,
        RlsSessionContextSnapshot? rlsSnapshot,
        RlsSessionStateTracker? rlsTracker,
        CancellationToken ct
    )
    {
        var qualifiedTable = FormatQualifiedTable(meta.Schema, meta.Table, DatabaseProvider.Oracle);
        var idCol = QuotePg(meta.IdColumn);
        var tenantCol = QuotePg(meta.TenantIdColumn);
        var seqCol = QuotePg(meta.SequenceKeyColumn);
        var periodCol = QuotePg(meta.PeriodKeyColumn);
        var lastCol = QuotePg(meta.LastNumberColumn);
        var updatedCol = QuotePg(meta.UpdatedAtUtcColumn);

        var mappingSource = db.GetService<IRelationalTypeMappingSource>();
        var ownTransaction =
            db.Database.CurrentTransaction is null
            && System.Transactions.Transaction.Current is null
                ? await db.Database.BeginTransactionAsync(ct)
                : null;

        try
        {
            if (rlsSnapshot is not null)
            {
                var fingerprint = rlsSnapshot.ComputeFingerprint();
                if (rlsTracker?.IsConnectionStamped(connection, fingerprint) != true)
                {
                    await RlsProviderSqlAdapter.ApplyContextAsync(
                        connection,
                        db.Database.CurrentTransaction?.GetDbTransaction(),
                        DatabaseProvider.Oracle,
                        rlsSnapshot,
                        ct
                    );
                    rlsTracker?.MarkConnectionStamped(connection, fingerprint);
                }
            }
            var updateSql = $"""
                UPDATE {qualifiedTable}
                SET {lastCol} = {lastCol} + 1, {updatedCol} = :p0
                WHERE {tenantCol} = :p1 AND {seqCol} = :p2 AND {periodCol} = :p3
                """;

            var rows = await ExecuteNonQueryOracleAsync(
                db,
                connection,
                mappingSource,
                updateSql,
                [
                    ("p0", utcNow, meta.UpdatedAtUtcProperty),
                    ("p1", tenantId, meta.TenantIdProperty),
                    ("p2", sequenceKey, meta.SequenceKeyProperty),
                    ("p3", periodKey, meta.PeriodKeyProperty),
                ],
                ct
            );

            if (rows == 0)
            {
                var inserted = false;
                for (var attempt = 0; attempt < 3 && !inserted; attempt++)
                {
                    try
                    {
                        var insertSql = $"""
                            INSERT INTO {qualifiedTable} ({idCol}, {tenantCol}, {seqCol}, {periodCol}, {lastCol}, {updatedCol})
                            VALUES (:p0, :p1, :p2, :p3, 1, :p4)
                            """;
                        await ExecuteNonQueryOracleAsync(
                            db,
                            connection,
                            mappingSource,
                            insertSql,
                            [
                                ("p0", Guid.NewGuid(), meta.IdProperty),
                                ("p1", tenantId, meta.TenantIdProperty),
                                ("p2", sequenceKey, meta.SequenceKeyProperty),
                                ("p3", periodKey, meta.PeriodKeyProperty),
                                ("p4", utcNow, meta.UpdatedAtUtcProperty),
                            ],
                            ct
                        );
                        inserted = true;
                        if (ownTransaction is not null)
                        {
                            await ownTransaction.CommitAsync(ct);
                        }
                        return 1L;
                    }
                    catch (DbException ex) when (IsOracleUniqueViolation(ex))
                    {
                        rows = await ExecuteNonQueryOracleAsync(
                            db,
                            connection,
                            mappingSource,
                            updateSql,
                            [
                                ("p0", utcNow, meta.UpdatedAtUtcProperty),
                                ("p1", tenantId, meta.TenantIdProperty),
                                ("p2", sequenceKey, meta.SequenceKeyProperty),
                                ("p3", periodKey, meta.PeriodKeyProperty),
                            ],
                            ct
                        );
                        if (rows > 0)
                        {
                            break;
                        }
                    }
                }
            }

            var selectSql = $"""
                SELECT {lastCol}
                FROM {qualifiedTable}
                WHERE {tenantCol} = :p0 AND {seqCol} = :p1 AND {periodCol} = :p2
                """;
            await using var selectCmd = CreateCommand(db, connection, selectSql);
            AddMappedParameter(selectCmd, mappingSource, "p0", tenantId, meta.TenantIdProperty);
            AddMappedParameter(
                selectCmd,
                mappingSource,
                "p1",
                sequenceKey,
                meta.SequenceKeyProperty
            );
            AddMappedParameter(selectCmd, mappingSource, "p2", periodKey, meta.PeriodKeyProperty);

            var scalar = await selectCmd.ExecuteScalarAsync(ct);
            var nextVal = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);

            if (ownTransaction is not null)
            {
                await ownTransaction.CommitAsync(ct);
            }

            return nextVal;
        }
        catch
        {
            if (ownTransaction is not null)
            {
                await ownTransaction.RollbackAsync(CancellationToken.None);
            }
            throw;
        }
        finally
        {
            if (ownTransaction is not null)
            {
                await ownTransaction.DisposeAsync();
            }
        }
    }

    private static async Task EnsureFloorOracleAsync(
        CoreDbContext db,
        DbConnection connection,
        SequenceTableMetadata meta,
        Guid tenantId,
        string sequenceKey,
        string periodKey,
        long minValue,
        DateTime utcNow,
        RlsSessionContextSnapshot? rlsSnapshot,
        RlsSessionStateTracker? rlsTracker,
        CancellationToken ct
    )
    {
        var qualifiedTable = FormatQualifiedTable(meta.Schema, meta.Table, DatabaseProvider.Oracle);
        var idCol = QuotePg(meta.IdColumn);
        var tenantCol = QuotePg(meta.TenantIdColumn);
        var seqCol = QuotePg(meta.SequenceKeyColumn);
        var periodCol = QuotePg(meta.PeriodKeyColumn);
        var lastCol = QuotePg(meta.LastNumberColumn);
        var updatedCol = QuotePg(meta.UpdatedAtUtcColumn);

        var mappingSource = db.GetService<IRelationalTypeMappingSource>();
        var ownTransaction =
            db.Database.CurrentTransaction is null
            && System.Transactions.Transaction.Current is null
                ? await db.Database.BeginTransactionAsync(ct)
                : null;

        try
        {
            if (rlsSnapshot is not null)
            {
                var fingerprint = rlsSnapshot.ComputeFingerprint();
                if (rlsTracker?.IsConnectionStamped(connection, fingerprint) != true)
                {
                    await RlsProviderSqlAdapter.ApplyContextAsync(
                        connection,
                        db.Database.CurrentTransaction?.GetDbTransaction(),
                        DatabaseProvider.Oracle,
                        rlsSnapshot,
                        ct
                    );
                    rlsTracker?.MarkConnectionStamped(connection, fingerprint);
                }
            }
            var updateSql = $"""
                UPDATE {qualifiedTable}
                SET {lastCol} = CASE WHEN {lastCol} < :p0 THEN :p1 ELSE {lastCol} END, {updatedCol} = :p2
                WHERE {tenantCol} = :p3 AND {seqCol} = :p4 AND {periodCol} = :p5
                """;
            (string Name, object Value, IProperty Property)[] updateParameters =
            [
                ("p0", minValue, meta.LastNumberProperty),
                ("p1", minValue, meta.LastNumberProperty),
                ("p2", utcNow, meta.UpdatedAtUtcProperty),
                ("p3", tenantId, meta.TenantIdProperty),
                ("p4", sequenceKey, meta.SequenceKeyProperty),
                ("p5", periodKey, meta.PeriodKeyProperty),
            ];

            var rows = await ExecuteNonQueryOracleAsync(
                db,
                connection,
                mappingSource,
                updateSql,
                updateParameters,
                ct
            );

            if (rows == 0)
            {
                for (var attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        var insertSql = $"""
                            INSERT INTO {qualifiedTable} ({idCol}, {tenantCol}, {seqCol}, {periodCol}, {lastCol}, {updatedCol})
                            VALUES (:p0, :p1, :p2, :p3, :p4, :p5)
                            """;
                        await ExecuteNonQueryOracleAsync(
                            db,
                            connection,
                            mappingSource,
                            insertSql,
                            [
                                ("p0", Guid.NewGuid(), meta.IdProperty),
                                ("p1", tenantId, meta.TenantIdProperty),
                                ("p2", sequenceKey, meta.SequenceKeyProperty),
                                ("p3", periodKey, meta.PeriodKeyProperty),
                                ("p4", minValue, meta.LastNumberProperty),
                                ("p5", utcNow, meta.UpdatedAtUtcProperty),
                            ],
                            ct
                        );
                        break;
                    }
                    catch (DbException ex) when (IsOracleUniqueViolation(ex))
                    {
                        rows = await ExecuteNonQueryOracleAsync(
                            db,
                            connection,
                            mappingSource,
                            updateSql,
                            updateParameters,
                            ct
                        );
                        if (rows > 0)
                        {
                            break;
                        }
                    }
                }
            }

            if (ownTransaction is not null)
            {
                await ownTransaction.CommitAsync(ct);
            }
        }
        catch
        {
            if (ownTransaction is not null)
            {
                await ownTransaction.RollbackAsync(CancellationToken.None);
            }
            throw;
        }
        finally
        {
            if (ownTransaction is not null)
            {
                await ownTransaction.DisposeAsync();
            }
        }
    }

    private static async Task<int> ExecuteNonQueryOracleAsync(
        CoreDbContext db,
        DbConnection connection,
        IRelationalTypeMappingSource mappingSource,
        string sql,
        (string Name, object Value, IProperty Property)[] parameters,
        CancellationToken ct
    )
    {
        await using var cmd = CreateCommand(db, connection, sql);
        foreach (var (name, value, property) in parameters)
        {
            AddMappedParameter(cmd, mappingSource, name, value, property);
        }

        return await cmd.ExecuteNonQueryAsync(ct);
    }

    private static bool IsOracleUniqueViolation(DbException ex)
    {
        var prop = ex.GetType().GetProperty("Number");
        if (prop?.GetValue(ex) is int number && number == OracleUniqueConstraintErrorNumber)
        {
            return true;
        }

        return ex.Message.Contains("ORA-00001", StringComparison.OrdinalIgnoreCase);
    }

    private static RlsSessionContextSnapshot? CaptureRlsSnapshotIfEnabled(
        IServiceProvider serviceProvider
    )
    {
        var rlsOptions = serviceProvider.GetService<IOptions<RowLevelSecurityOptions>>()?.Value;
        if (rlsOptions is not null && !rlsOptions.IsActive)
        {
            return null;
        }

        var accessor = serviceProvider.GetService<IRlsContextAccessor>();
        return accessor?.Capture() ?? RlsSessionContextSnapshot.Empty;
    }

    private static DbCommand CreateCommand(
        CoreDbContext db,
        DbConnection connection,
        string sql,
        DbTransaction? transactionOverride = null
    )
    {
        var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandType = CommandType.Text;
        cmd.Transaction = transactionOverride ?? db.Database.CurrentTransaction?.GetDbTransaction();
        return cmd;
    }

    private static void AddMappedParameter(
        DbCommand cmd,
        IRelationalTypeMappingSource mappingSource,
        string name,
        object value,
        IProperty property
    )
    {
        var mapping = mappingSource.FindMapping(property);
        if (mapping is not null)
        {
            cmd.Parameters.Add(mapping.CreateParameter(cmd, name, value));
            return;
        }

        var param = cmd.CreateParameter();
        param.ParameterName = name;
        param.Value = value;
        cmd.Parameters.Add(param);
    }

    private static SequenceTableMetadata ResolveTableMetadata(CoreDbContext db)
    {
        var entityType = db.Model.FindEntityType(typeof(CoreSequenceCounter))
            ?? throw new InvalidOperationException(
                "CoreSequenceCounter entity type is not mapped in CoreDbContext."
            );

        var tableName = SqlIdentifier.Require(entityType.GetTableName() ?? "CoreSequenceCounters");
        var schema = SqlIdentifier.RequireOptional(entityType.GetSchema());
        var storeObject = StoreObjectIdentifier.Table(tableName, schema);

        IProperty Prop(string name) =>
            entityType.FindProperty(name)
            ?? throw new InvalidOperationException(
                $"Property '{name}' is not mapped on CoreSequenceCounter."
            );

        string Col(IProperty prop) =>
            SqlIdentifier.Require(prop.GetColumnName(storeObject) ?? prop.Name);

        var idProp = Prop(nameof(CoreSequenceCounter.Id));
        var tenantProp = Prop(nameof(CoreSequenceCounter.TenantId));
        var seqProp = Prop(nameof(CoreSequenceCounter.SequenceKey));
        var periodProp = Prop(nameof(CoreSequenceCounter.PeriodKey));
        var lastProp = Prop(nameof(CoreSequenceCounter.LastNumber));
        var updatedProp = Prop(nameof(CoreSequenceCounter.UpdatedAtUtc));

        return new SequenceTableMetadata(
            schema,
            tableName,
            idProp,
            Col(idProp),
            tenantProp,
            Col(tenantProp),
            seqProp,
            Col(seqProp),
            periodProp,
            Col(periodProp),
            lastProp,
            Col(lastProp),
            updatedProp,
            Col(updatedProp)
        );
    }

    private static string ResolvePeriodKey(SequenceResetPeriod resetPeriod, DateTime utcNow) =>
        resetPeriod switch
        {
            SequenceResetPeriod.None => "ALL",
            SequenceResetPeriod.Yearly => utcNow.ToString("yyyy", CultureInfo.InvariantCulture),
            _ => throw new ArgumentOutOfRangeException(
                nameof(resetPeriod),
                resetPeriod,
                "Unsupported SequenceResetPeriod value."
            ),
        };

    private static string FormatQualifiedTable(
        string? schema,
        string table,
        DatabaseProvider provider
    ) =>
        provider switch
        {
            DatabaseProvider.SqlServer => string.IsNullOrWhiteSpace(schema)
                ? QuoteSqlServer(table)
                : $"{QuoteSqlServer(schema)}.{QuoteSqlServer(table)}",
            _ => string.IsNullOrWhiteSpace(schema)
                ? QuotePg(table)
                : $"{QuotePg(schema)}.{QuotePg(table)}",
        };

    private static string QuotePg(string identifier) => $"\"{identifier}\"";

    private static string QuoteSqlServer(string identifier) => $"[{identifier}]";

    private static string FormatSequence(string pattern, long nextVal, DateTime now)
    {
        var formatted = pattern
            .Replace(
                "{YYYY}",
                now.ToString("yyyy", CultureInfo.InvariantCulture),
                StringComparison.OrdinalIgnoreCase
            )
            .Replace(
                "{YY}",
                now.ToString("yy", CultureInfo.InvariantCulture),
                StringComparison.OrdinalIgnoreCase
            )
            .Replace(
                "{MM}",
                now.ToString("MM", CultureInfo.InvariantCulture),
                StringComparison.OrdinalIgnoreCase
            )
            .Replace(
                "{DD}",
                now.ToString("dd", CultureInfo.InvariantCulture),
                StringComparison.OrdinalIgnoreCase
            );

        formatted = SeqTokenRegex()
            .Replace(formatted, match =>
            {
                var widthGroup = match.Groups[1].Value;
                var width = string.IsNullOrEmpty(widthGroup)
                    ? 4
                    : int.Parse(widthGroup, CultureInfo.InvariantCulture);
                return nextVal.ToString($"D{width}", CultureInfo.InvariantCulture);
            });

        formatted = RandTokenRegex()
            .Replace(formatted, match =>
            {
                var widthGroup = match.Groups[1].Value;
                var len = string.IsNullOrEmpty(widthGroup)
                    ? 4
                    : Math.Clamp(int.Parse(widthGroup, CultureInfo.InvariantCulture), 1, 32);
                const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
                return string.Create(len, chars, static (span, alphabet) =>
                {
                    for (var i = 0; i < span.Length; i++)
                    {
                        span[i] = alphabet[Random.Shared.Next(alphabet.Length)];
                    }
                });
            });

        formatted = ZeroPadTokenRegex()
            .Replace(formatted, match =>
            {
                var width = match.Groups[1].Value.Length;
                return nextVal.ToString($"D{width}", CultureInfo.InvariantCulture);
            });

        return formatted;
    }

    [GeneratedRegex(@"\{SEQ(?::(\d+))?\}", RegexOptions.IgnoreCase)]
    private static partial Regex SeqTokenRegex();

    [GeneratedRegex(@"\{RAND(?::(\d+))?\}", RegexOptions.IgnoreCase)]
    private static partial Regex RandTokenRegex();

    [GeneratedRegex(@"\{(0+)\}")]
    private static partial Regex ZeroPadTokenRegex();
}
