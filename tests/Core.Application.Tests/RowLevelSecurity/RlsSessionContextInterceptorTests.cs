using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Core.Application.Tests.RowLevelSecurity;

/// <summary>
/// Deterministic provider-contract tests for <see cref="RlsDbTransactionInterceptor"/>,
/// <see cref="RlsDbCommandInterceptor"/>, <see cref="RlsDbConnectionInterceptor"/>, and
/// <see cref="RlsProviderSqlAdapter"/> verifying exact SQL, parameters, transaction lifecycle,
/// zero <see cref="DbCommand.CommandText"/> rewriting, and pool-reset hygiene across
/// PostgreSQL, SQL Server, and Oracle.
/// </summary>
public sealed class RlsSessionContextInterceptorTests
{
    private static readonly Guid TenantA = Guid.Parse("01020304-0506-0708-090a-0b0c0d0e0f10");
    private static readonly Guid TenantB = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");

    [Fact]
    public async Task PostgreSql_ExplicitTransaction_StampsTransactionLocalSetConfigOncePerTx()
    {
        var snapshot = new RlsSessionContextSnapshot(
            EffectiveTenantId: TenantA,
            HomeTenantId: TenantA,
            AllowedTenantIds: [TenantA, TenantB],
            IsPlatformScope: false,
            ElevationReason: RlsElevationReason.None
        );

        var accessor = new MutableRlsContextAccessor(snapshot);
        var tracker = new RlsSessionStateTracker();
        var options = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
            }
        );

        var txInterceptor = new RlsDbTransactionInterceptor(accessor, tracker, options);
        var cmdInterceptor = new RlsDbCommandInterceptor(
            accessor,
            tracker,
            options,
            NullLogger<RlsDbCommandInterceptor>.Instance
        );

        using var conn = new RecordingNpgsqlConnection();
        conn.Open();
        using var tx = conn.BeginTransaction();

        await txInterceptor.TransactionStartedAsync(
            conn,
            CreateTransactionEndEventData(conn, tx),
            tx
        );

        // Two commands within the same transaction with unchanged fingerprint pay 0 additional round-trips
        using var cmd1 = conn.CreateCommand();
        cmd1.Transaction = tx;
        cmd1.CommandText = "SELECT id FROM crm.crm_leads;";
        await cmdInterceptor.ReaderExecutingAsync(cmd1, CreateCommandEventData(), default);

        using var cmd2 = conn.CreateCommand();
        cmd2.Transaction = tx;
        cmd2.CommandText = "SELECT count(*) FROM crm.crm_leads;";
        await cmdInterceptor.ScalarExecutingAsync(cmd2, CreateCommandEventData(), default);

        Assert.Single(conn.ExecutedCommands);
        var stamped = conn.ExecutedCommands[0];
        Assert.Equal(RlsProviderSqlAdapter.PostgreSqlApplySql, stamped.CommandText);
        Assert.Same(tx, stamped.Transaction);
        Assert.Equal(TenantA.ToString("D"), stamped.Parameters["@tid"]);
        Assert.Equal(TenantA.ToString("D"), stamped.Parameters["@htid"]);
        Assert.Equal($"{TenantA:D},{TenantB:D}", stamped.Parameters["@atids"]);
        Assert.Equal("false", stamped.Parameters["@plat"]);
        Assert.Equal("false", stamped.Parameters["@bypass"]);

        // Original command SQL was never rewritten
        Assert.Equal("SELECT id FROM crm.crm_leads;", cmd1.CommandText);
        Assert.Equal("SELECT count(*) FROM crm.crm_leads;", cmd2.CommandText);

        // Mid-transaction elevation change re-stamps once
        accessor.Current = snapshot with { ElevationReason = RlsElevationReason.PreAuthLookup };
        await cmdInterceptor.ScalarExecutingAsync(cmd2, CreateCommandEventData(), default);

        Assert.Equal(2, conn.ExecutedCommands.Count);
        Assert.Equal("true", conn.ExecutedCommands[1].Parameters["@bypass"]);
    }

    [Fact]
    public async Task PostgreSql_StandaloneCommand_OpensAmbientTx_NeverRewritesSql_CommitsOnDisposeAndRollsBackOnFailure()
    {
        var snapshot = new RlsSessionContextSnapshot(
            EffectiveTenantId: TenantA,
            HomeTenantId: TenantA,
            AllowedTenantIds: [],
            IsPlatformScope: false,
            ElevationReason: RlsElevationReason.None
        );

        var accessor = new MutableRlsContextAccessor(snapshot);
        var tracker = new RlsSessionStateTracker();
        var options = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
            }
        );
        var cmdInterceptor = new RlsDbCommandInterceptor(
            accessor,
            tracker,
            options,
            NullLogger<RlsDbCommandInterceptor>.Instance
        );

        using var conn = new RecordingNpgsqlConnection();
        conn.Open();

        // 1. Standalone Reader command -> opens ambient tx, stamps set_config(..., true), commits on DataReaderDisposing
        using var readerCmd = conn.CreateCommand();
        const string originalQuery = "SELECT * FROM crm.crm_leads WHERE id = @p0;";
        readerCmd.CommandText = originalQuery;
        Assert.Null(readerCmd.Transaction);

        await cmdInterceptor.ReaderExecutingAsync(readerCmd, CreateCommandEventData(), default);

        Assert.Equal(originalQuery, readerCmd.CommandText);
        var ambientTx = Assert.IsType<RecordingDbTransaction>(readerCmd.Transaction);
        Assert.Single(conn.ExecutedCommands);
        Assert.Contains(
            "pg_catalog.set_config('app.current_tenant_id', @tid, true)",
            conn.ExecutedCommands[0].CommandText,
            StringComparison.Ordinal
        );

        var fakeReader = new RecordingDbDataReader();
        cmdInterceptor.DataReaderDisposing(
            readerCmd,
            CreateDataReaderDisposingEventData(fakeReader),
            default
        );

        Assert.True(fakeReader.IsClosed);
        Assert.True(ambientTx.Committed);
        Assert.False(ambientTx.RolledBack);
        Assert.True(ambientTx.Disposed);
        Assert.Null(readerCmd.Transaction);

        // 2. Standalone NonQuery command that fails -> rolls back and disposes ambient tx cleanly
        using var failingCmd = conn.CreateCommand();
        failingCmd.CommandText = "UPDATE crm.crm_leads SET title = 'x';";
        await cmdInterceptor.NonQueryExecutingAsync(failingCmd, CreateCommandEventData(), default);

        var failedTx = Assert.IsType<RecordingDbTransaction>(failingCmd.Transaction);
        await cmdInterceptor.CommandFailedAsync(failingCmd, eventData: null!);

        Assert.False(failedTx.Committed);
        Assert.True(failedTx.RolledBack);
        Assert.True(failedTx.Disposed);
        Assert.Null(failingCmd.Transaction);

        // 3. Standalone Scalar command -> commits on ScalarExecutedAsync
        using var scalarCmd = conn.CreateCommand();
        scalarCmd.CommandText = "SELECT COUNT(*) FROM crm.crm_leads;";
        await cmdInterceptor.ScalarExecutingAsync(scalarCmd, CreateCommandEventData(), default);
        var scalarTx = Assert.IsType<RecordingDbTransaction>(scalarCmd.Transaction);
        await cmdInterceptor.ScalarExecutedAsync(scalarCmd, eventData: null!, result: 1);

        Assert.True(scalarTx.Committed);
        Assert.True(scalarTx.Disposed);
    }

    [Fact]
    public async Task PostgreSql_SplitQueryOverlappingReaders_ReusesSingleAmbientTransactionLease_AndCommitsOnlyWhenLastReaderDisposes()
    {
        var snapshot = new RlsSessionContextSnapshot(
            EffectiveTenantId: TenantA,
            HomeTenantId: TenantA,
            AllowedTenantIds: [],
            IsPlatformScope: false,
            ElevationReason: RlsElevationReason.None
        );

        var accessor = new MutableRlsContextAccessor(snapshot);
        var tracker = new RlsSessionStateTracker();
        var options = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
            }
        );
        var cmdInterceptor = new RlsDbCommandInterceptor(
            accessor,
            tracker,
            options,
            NullLogger<RlsDbCommandInterceptor>.Instance
        );

        using var conn = new RecordingNpgsqlConnection();
        conn.Open();

        // Parent query starts ambient transaction
        using var parentCmd = conn.CreateCommand();
        parentCmd.CommandText = "SELECT id FROM entitlements.invoices;";
        await cmdInterceptor.ReaderExecutingAsync(parentCmd, CreateCommandEventData(), default);
        var parentTx = Assert.IsType<RecordingDbTransaction>(parentCmd.Transaction);
        Assert.Single(conn.ExecutedCommands);

        // Child split query executes BEFORE parent DataReaderDisposing fires: must reuse parentTx with 0 extra set_config round-trips
        using var childCmd = conn.CreateCommand();
        childCmd.CommandText = "SELECT id FROM entitlements.invoice_line_items;";
        await cmdInterceptor.ReaderExecutingAsync(childCmd, CreateCommandEventData(), default);
        Assert.Same(parentTx, childCmd.Transaction);
        Assert.Single(conn.ExecutedCommands);

        // Disposing child reader first MUST NOT commit the shared transaction while parent still holds a lease
        var childReader = new RecordingDbDataReader();
        cmdInterceptor.DataReaderDisposing(
            childCmd,
            CreateDataReaderDisposingEventData(childReader),
            default
        );
        Assert.False(parentTx.Committed);
        Assert.False(parentTx.Disposed);
        Assert.Null(childCmd.Transaction);

        // Disposing parent reader releases the final ref and commits/disposes cleanly
        var parentReader = new RecordingDbDataReader();
        cmdInterceptor.DataReaderDisposing(
            parentCmd,
            CreateDataReaderDisposingEventData(parentReader),
            default
        );
        Assert.True(parentTx.Committed);
        Assert.True(parentTx.Disposed);
        Assert.Null(parentCmd.Transaction);
    }

    [Fact]
    public async Task SqlServer_StampsOnConnectionOpened_ReStampsOnFingerprintChange_AndClearsOnConnectionClosing()
    {
        var snapshotA = new RlsSessionContextSnapshot(
            EffectiveTenantId: TenantA,
            HomeTenantId: TenantA,
            AllowedTenantIds: [],
            IsPlatformScope: false,
            ElevationReason: RlsElevationReason.None
        );

        var accessor = new MutableRlsContextAccessor(snapshotA);
        var tracker = new RlsSessionStateTracker();
        var options = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
            }
        );

        var connInterceptor = new RlsDbConnectionInterceptor(
            accessor,
            tracker,
            options,
            NullLogger<RlsDbConnectionInterceptor>.Instance
        );
        var cmdInterceptor = new RlsDbCommandInterceptor(
            accessor,
            tracker,
            options,
            NullLogger<RlsDbCommandInterceptor>.Instance
        );

        using var conn = new RecordingSqlConnection();
        conn.Open();

        // ConnectionOpened stamps TenantA
        await connInterceptor.ConnectionOpenedAsync(conn, CreateConnectionEndEventData(conn));
        Assert.Single(conn.ExecutedCommands);
        Assert.Equal(RlsProviderSqlAdapter.SqlServerApplySql, conn.ExecutedCommands[0].CommandText);
        Assert.Equal(TenantA.ToString("D"), conn.ExecutedCommands[0].Parameters["@tid"]);

        // Same fingerprint command pays 0 extra round-trips
        using var cmd1 = conn.CreateCommand();
        cmd1.CommandText = "SELECT TOP 1 Id FROM [crm].[CrmLeads];";
        await cmdInterceptor.ReaderExecutingAsync(cmd1, CreateCommandEventData(), default);
        Assert.Single(conn.ExecutedCommands);

        // Switching fingerprint to TenantB triggers re-stamp
        accessor.Current = snapshotA with { EffectiveTenantId = TenantB };
        await cmdInterceptor.ReaderExecutingAsync(cmd1, CreateCommandEventData(), default);
        Assert.Equal(2, conn.ExecutedCommands.Count);
        Assert.Equal(TenantB.ToString("D"), conn.ExecutedCommands[1].Parameters["@tid"]);

        // ConnectionClosing clears all 5 SESSION_CONTEXT keys to NULL
        await connInterceptor.ConnectionClosingAsync(
            conn,
            CreateConnectionEventData(conn),
            default
        );
        Assert.Equal(3, conn.ExecutedCommands.Count);
        Assert.Equal(RlsProviderSqlAdapter.SqlServerClearSql, conn.ExecutedCommands[2].CommandText);
        Assert.Contains(
            "@value = NULL",
            conn.ExecutedCommands[2].CommandText,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task Oracle_StampsMixedEndianRaw16HexOnConnectionOpened_AndCallsClearContextOnClosing()
    {
        var snapshot = new RlsSessionContextSnapshot(
            EffectiveTenantId: TenantA,
            HomeTenantId: TenantB,
            AllowedTenantIds: [TenantA],
            IsPlatformScope: false,
            ElevationReason: RlsElevationReason.None
        );

        var accessor = new MutableRlsContextAccessor(snapshot);
        var tracker = new RlsSessionStateTracker();
        var options = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
            }
        );

        var connInterceptor = new RlsDbConnectionInterceptor(
            accessor,
            tracker,
            options,
            NullLogger<RlsDbConnectionInterceptor>.Instance
        );

        using var conn = new RecordingOracleConnection();
        conn.Open();

        await connInterceptor.ConnectionOpenedAsync(conn, CreateConnectionEndEventData(conn));
        Assert.Single(conn.ExecutedCommands);

        var apply = conn.ExecutedCommands[0];
        Assert.Equal(RlsProviderSqlAdapter.OracleApplySql, apply.CommandText);
        Assert.Equal(Convert.ToHexString(TenantA.ToByteArray()), apply.Parameters["tid_hex"]);
        Assert.Equal(Convert.ToHexString(TenantB.ToByteArray()), apply.Parameters["htid_hex"]);
        Assert.Equal(Convert.ToHexString(TenantA.ToByteArray()), apply.Parameters["atids_hex"]);
        Assert.Equal("false", apply.Parameters["plat"]);
        Assert.Equal("false", apply.Parameters["bypass"]);
        Assert.True(apply.BindByName);

        await connInterceptor.ConnectionClosingAsync(
            conn,
            CreateConnectionEventData(conn),
            default
        );
        Assert.Equal(2, conn.ExecutedCommands.Count);
        Assert.Equal(RlsProviderSqlAdapter.OracleClearSql, conn.ExecutedCommands[1].CommandText);
    }

    [Fact]
    public async Task HierarchyRead_NeverActivatesBypass_AcrossAllThreeProviders()
    {
        var hierarchySnapshot = new RlsSessionContextSnapshot(
            EffectiveTenantId: TenantA,
            HomeTenantId: TenantA,
            AllowedTenantIds: [TenantA, TenantB],
            IsPlatformScope: false,
            ElevationReason: RlsElevationReason.HierarchyRead
        );

        Assert.False(hierarchySnapshot.IsBypassActive);

        // PostgreSQL
        using (var pgConn = new RecordingNpgsqlConnection())
        {
            pgConn.Open();
            using var tx = pgConn.BeginTransaction();
            await RlsProviderSqlAdapter.ApplyContextAsync(
                pgConn,
                tx,
                Core.Infrastructure.Database.DatabaseProvider.PostgreSql,
                hierarchySnapshot
            );

            var stamped = Assert.Single(pgConn.ExecutedCommands);
            Assert.Equal("false", stamped.Parameters["@bypass"]);
            Assert.Equal($"{TenantA:D},{TenantB:D}", stamped.Parameters["@atids"]);
        }

        // SQL Server
        using (var sqlConn = new RecordingSqlConnection())
        {
            sqlConn.Open();
            await RlsProviderSqlAdapter.ApplyContextAsync(
                sqlConn,
                transaction: null,
                Core.Infrastructure.Database.DatabaseProvider.SqlServer,
                hierarchySnapshot
            );

            var stamped = Assert.Single(sqlConn.ExecutedCommands);
            Assert.Equal("false", stamped.Parameters["@bypass"]);
            Assert.Equal($"{TenantA:D},{TenantB:D}", stamped.Parameters["@atids"]);
        }

        // Oracle
        using (var oraConn = new RecordingOracleConnection())
        {
            oraConn.Open();
            await RlsProviderSqlAdapter.ApplyContextAsync(
                oraConn,
                transaction: null,
                Core.Infrastructure.Database.DatabaseProvider.Oracle,
                hierarchySnapshot
            );

            var stamped = Assert.Single(oraConn.ExecutedCommands);
            Assert.Equal("false", stamped.Parameters["bypass"]);
            Assert.Contains(
                Convert.ToHexString(TenantB.ToByteArray()),
                Assert.IsType<string>(stamped.Parameters["atids_hex"]),
                StringComparison.Ordinal
            );
        }
    }

    [Theory]
    [InlineData("-- VACUUM\nSELECT 'CONCURRENTLY' AS label FROM crm.crm_leads;", true)]
    [InlineData(
        "/* CREATE DATABASE note */ SELECT * FROM crm.crm_leads WHERE body = 'ALTER SYSTEM';",
        true
    )]
    [InlineData("SELECT vacuum_flag, drop_database_note FROM crm.crm_leads;", true)]
    [InlineData("  -- maintenance\nVACUUM ANALYZE crm.crm_leads;", false)]
    [InlineData(
        "/* maintenance */ CREATE UNIQUE INDEX CONCURRENTLY idx_leads ON crm.crm_leads (tenant_id);",
        false
    )]
    [InlineData("DROP INDEX CONCURRENTLY idx_leads;", false)]
    [InlineData("ALTER SYSTEM SET work_mem = '64MB';", false)]
    [InlineData("REFRESH MATERIALIZED VIEW CONCURRENTLY analytics.mv_summary;", false)]
    [InlineData("REINDEX (VERBOSE) TABLE CONCURRENTLY crm.crm_leads;", false)]
    public async Task PostgreSql_LeadingKeywordDetection_IgnoresCommentsAndLiterals_ButSkipsNonTransactionalDdl(
        string sql,
        bool shouldWrapInAmbientTransaction
    )
    {
        var snapshot = new RlsSessionContextSnapshot(
            EffectiveTenantId: TenantA,
            HomeTenantId: TenantA,
            AllowedTenantIds: [],
            IsPlatformScope: false,
            ElevationReason: RlsElevationReason.None
        );

        var accessor = new MutableRlsContextAccessor(snapshot);
        var tracker = new RlsSessionStateTracker();
        var options = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
            }
        );
        var cmdInterceptor = new RlsDbCommandInterceptor(
            accessor,
            tracker,
            options,
            NullLogger<RlsDbCommandInterceptor>.Instance
        );

        using var conn = new RecordingNpgsqlConnection();
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmdInterceptor.ReaderExecutingAsync(cmd, CreateCommandEventData(), default);

        if (shouldWrapInAmbientTransaction)
        {
            var tx = Assert.IsType<RecordingDbTransaction>(cmd.Transaction);
            Assert.Single(conn.ExecutedCommands);
            Assert.Equal(
                RlsProviderSqlAdapter.PostgreSqlApplySql,
                conn.ExecutedCommands[0].CommandText
            );
            cmdInterceptor.DataReaderDisposing(
                cmd,
                CreateDataReaderDisposingEventData(new RecordingDbDataReader()),
                default
            );
            Assert.True(tx.Committed);
        }
        else
        {
            Assert.Null(cmd.Transaction);
            Assert.Empty(conn.ExecutedCommands);
        }
    }

    private static ConnectionEndEventData CreateConnectionEndEventData(DbConnection connection) =>
        new(
            eventDefinition: null!,
            messageGenerator: (_, _) => string.Empty,
            connection: connection,
            context: null,
            connectionId: Guid.NewGuid(),
            async: true,
            startTime: DateTimeOffset.UtcNow,
            duration: TimeSpan.Zero
        );

    private static ConnectionEventData CreateConnectionEventData(DbConnection connection) =>
        new(
            eventDefinition: null!,
            messageGenerator: (_, _) => string.Empty,
            connection: connection,
            context: null,
            connectionId: Guid.NewGuid(),
            async: true,
            startTime: DateTimeOffset.UtcNow
        );

    private static TransactionEndEventData CreateTransactionEndEventData(
        DbConnection connection,
        DbTransaction transaction
    ) =>
        new(
            eventDefinition: null!,
            messageGenerator: (_, _) => string.Empty,
            transaction: transaction,
            context: null,
            transactionId: Guid.NewGuid(),
            connectionId: Guid.NewGuid(),
            async: true,
            startTime: DateTimeOffset.UtcNow,
            duration: TimeSpan.Zero
        );

    private static CommandEventData CreateCommandEventData() =>
        new(
            eventDefinition: null!,
            messageGenerator: (_, _) => string.Empty,
            connection: null!,
            command: null!,
            logCommandText: string.Empty,
            context: null,
            executeMethod: DbCommandMethod.ExecuteReader,
            commandId: Guid.NewGuid(),
            connectionId: Guid.NewGuid(),
            async: true,
            logParameterValues: false,
            startTime: DateTimeOffset.UtcNow,
            commandSource: CommandSource.LinqQuery
        );

    private static DataReaderDisposingEventData CreateDataReaderDisposingEventData(
        DbDataReader reader
    ) =>
        new(
            eventDefinition: null!,
            messageGenerator: (_, _) => string.Empty,
            command: null!,
            dataReader: reader,
            context: null,
            commandId: Guid.NewGuid(),
            connectionId: Guid.NewGuid(),
            recordsAffected: 0,
            readCount: 1,
            startTime: DateTimeOffset.UtcNow,
            duration: TimeSpan.Zero
        );

    private sealed class MutableRlsContextAccessor(RlsSessionContextSnapshot initial)
        : IRlsContextAccessor
    {
        public RlsSessionContextSnapshot Current { get; set; } = initial;

        public RlsSessionContextSnapshot Capture() => Current;
    }

    private sealed record RecordedCommand(
        string CommandText,
        DbTransaction? Transaction,
        Dictionary<string, object?> Parameters,
        bool BindByName
    );

    private abstract class RecordingDbConnectionBase : DbConnection
    {
        private ConnectionState _state = ConnectionState.Closed;

        public List<RecordedCommand> ExecutedCommands { get; } = [];

        [AllowNull]
        public override string ConnectionString { get; set; } =
            "Server=localhost;Database=recording;";
        public override string Database => "recording";
        public override string DataSource => "localhost";
        public override string ServerVersion => "1.0";
        public override ConnectionState State => _state;

        public override void Open() => _state = ConnectionState.Open;

        public override void Close() => _state = ConnectionState.Closed;

        public override void ChangeDatabase(string databaseName) { }

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
            new RecordingDbTransaction(this, isolationLevel);

        protected override DbCommand CreateDbCommand() => new RecordingDbCommand(this);
    }

    // Type names intentionally match RlsProviderSqlAdapter.ResolveProvider's provider classification
    private sealed class RecordingNpgsqlConnection : RecordingDbConnectionBase { }

    private sealed class RecordingSqlConnection : RecordingDbConnectionBase { }

    private sealed class RecordingOracleConnection : RecordingDbConnectionBase { }

    private sealed class RecordingDbTransaction(
        RecordingDbConnectionBase connection,
        IsolationLevel isolationLevel
    ) : DbTransaction
    {
        public bool Committed { get; private set; }
        public bool RolledBack { get; private set; }
        public bool Disposed { get; private set; }

        public override IsolationLevel IsolationLevel => isolationLevel;
        protected override DbConnection DbConnection => connection;

        public override void Commit() => Committed = true;

        public override void Rollback() => RolledBack = true;

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class RecordingDbCommand(RecordingDbConnectionBase connection) : DbCommand
    {
        private readonly RecordingDbParameterCollection _parameters = new();

        public bool BindByName { get; set; }

        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; } = 30;
        public override CommandType CommandType { get; set; } = CommandType.Text;
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; } = connection;
        protected override DbParameterCollection DbParameterCollection => _parameters;
        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel() { }

        public override void Prepare() { }

        public override int ExecuteNonQuery()
        {
            Record();
            return 1;
        }

        public override object ExecuteScalar()
        {
            Record();
            return 1;
        }

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            Record();
            return new RecordingDbDataReader();
        }

        protected override DbParameter CreateDbParameter() => new RecordingDbParameter();

        private void Record()
        {
            var paramSnapshot = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (DbParameter p in _parameters)
            {
                paramSnapshot[p.ParameterName] = p.Value == DBNull.Value ? null : p.Value;
            }

            connection.ExecutedCommands.Add(
                new RecordedCommand(CommandText, DbTransaction, paramSnapshot, BindByName)
            );
        }
    }

    private sealed class RecordingDbParameter : DbParameter
    {
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
        public override bool IsNullable { get; set; } = true;

        [AllowNull]
        public override string ParameterName { get; set; } = string.Empty;
        public override int Size { get; set; }

        [AllowNull]
        public override string SourceColumn { get; set; } = string.Empty;
        public override bool SourceColumnNullMapping { get; set; }
        public override object? Value { get; set; }

        public override void ResetDbType() { }
    }

    private sealed class RecordingDbParameterCollection : DbParameterCollection
    {
        private readonly List<DbParameter> _items = [];

        public override int Count => _items.Count;
        public override object SyncRoot => _items;

        public override int Add(object value)
        {
            _items.Add((DbParameter)value);
            return _items.Count - 1;
        }

        public override void AddRange(Array values)
        {
            foreach (DbParameter p in values)
                _items.Add(p);
        }

        public override void Clear() => _items.Clear();

        public override bool Contains(object value) => _items.Contains((DbParameter)value);

        public override bool Contains(string value) => IndexOf(value) >= 0;

        public override void CopyTo(Array array, int index) =>
            ((ICollection)_items).CopyTo(array, index);

        public override IEnumerator GetEnumerator() => _items.GetEnumerator();

        public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);

        public override int IndexOf(string parameterName) =>
            _items.FindIndex(p => p.ParameterName == parameterName);

        public override void Insert(int index, object value) =>
            _items.Insert(index, (DbParameter)value);

        public override void Remove(object value) => _items.Remove((DbParameter)value);

        public override void RemoveAt(int index) => _items.RemoveAt(index);

        public override void RemoveAt(string parameterName)
        {
            var idx = IndexOf(parameterName);
            if (idx >= 0)
                _items.RemoveAt(idx);
        }

        protected override DbParameter GetParameter(int index) => _items[index];

        protected override DbParameter GetParameter(string parameterName) =>
            _items[IndexOf(parameterName)];

        protected override void SetParameter(int index, DbParameter value) => _items[index] = value;

        protected override void SetParameter(string parameterName, DbParameter value) =>
            _items[IndexOf(parameterName)] = value;
    }

    private sealed class RecordingDbDataReader : DbDataReader
    {
        private bool _closed;
        public override bool IsClosed => _closed;

        public override void Close() => _closed = true;

        public override int Depth => 0;
        public override int FieldCount => 0;
        public override bool HasRows => false;
        public override int RecordsAffected => 0;
        public override object this[int ordinal] => throw new NotSupportedException();
        public override object this[string name] => throw new NotSupportedException();

        public override bool GetBoolean(int ordinal) => throw new NotSupportedException();

        public override byte GetByte(int ordinal) => throw new NotSupportedException();

        public override long GetBytes(
            int ordinal,
            long dataOffset,
            byte[]? buffer,
            int bufferOffset,
            int length
        ) => throw new NotSupportedException();

        public override char GetChar(int ordinal) => throw new NotSupportedException();

        public override long GetChars(
            int ordinal,
            long dataOffset,
            char[]? buffer,
            int bufferOffset,
            int length
        ) => throw new NotSupportedException();

        public override string GetDataTypeName(int ordinal) => throw new NotSupportedException();

        public override DateTime GetDateTime(int ordinal) => throw new NotSupportedException();

        public override decimal GetDecimal(int ordinal) => throw new NotSupportedException();

        public override double GetDouble(int ordinal) => throw new NotSupportedException();

        public override IEnumerator GetEnumerator() => Array.Empty<object>().GetEnumerator();

        public override Type GetFieldType(int ordinal) => throw new NotSupportedException();

        public override float GetFloat(int ordinal) => throw new NotSupportedException();

        public override Guid GetGuid(int ordinal) => throw new NotSupportedException();

        public override short GetInt16(int ordinal) => throw new NotSupportedException();

        public override int GetInt32(int ordinal) => throw new NotSupportedException();

        public override long GetInt64(int ordinal) => throw new NotSupportedException();

        public override string GetName(int ordinal) => throw new NotSupportedException();

        public override int GetOrdinal(string name) => throw new NotSupportedException();

        public override string GetString(int ordinal) => throw new NotSupportedException();

        public override object GetValue(int ordinal) => throw new NotSupportedException();

        public override int GetValues(object[] values) => 0;

        public override bool IsDBNull(int ordinal) => true;

        public override bool NextResult() => false;

        public override bool Read() => false;
    }
}
