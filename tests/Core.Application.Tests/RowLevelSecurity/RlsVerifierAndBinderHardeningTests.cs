using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.Persistence;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Core.Application.Tests.RowLevelSecurity;

/// <summary>
/// Regression tests verifying <see cref="RlsDbCommandInterceptor"/> detached-transaction guards
/// and <see cref="RlsRuntimeRoleVerifier"/> fail-closed verification of PostgreSQL
/// <c>pg_class.relrowsecurity</c> and <c>pg_class.relforcerowsecurity</c>.
/// </summary>
public sealed class RlsVerifierAndBinderHardeningTests
{
    private static readonly Guid TenantA = Guid.Parse("01020304-0506-0708-090a-0b0c0d0e0f10");

    [Fact]
    public async Task CommandInterceptor_SkipsSafely_WhenPostgreSqlTransactionHasNullConnection()
    {
        var accessor = new StaticRlsContextAccessor(
            new RlsSessionContextSnapshot(
                TenantA,
                TenantA,
                [TenantA],
                false,
                RlsElevationReason.None
            )
        );
        var tracker = new RlsSessionStateTracker();
        var options = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
            }
        );

        var interceptor = new RlsDbCommandInterceptor(
            accessor,
            tracker,
            options,
            NullLogger<RlsDbCommandInterceptor>.Instance
        );

        using var conn = new StubNpgsqlConnection("core", "audit_logs", returnsForcedRls: true);
        conn.Open();
        using var detachedTx = new DetachedNpgsqlTransaction();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = detachedTx;
        cmd.CommandText = "SELECT 1;";

        interceptor.ReaderExecuting(cmd, CreateCommandEventData(), default);
        await interceptor.ReaderExecutingAsync(cmd, CreateCommandEventData(), default);

        Assert.Empty(conn.ExecutedSql);
    }

    [Fact]
    public async Task RuntimeRoleVerifier_ThrowsInEnforceMode_WhenPostgresTableLacksForceRls()
    {
        var services = new ServiceCollection().BuildServiceProvider();
        var opts = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
                AllowUnrestrictedRuntimeRoleInDevelopment = false,
            }
        );
        var registry = new RlsPolicyRegistry();

        using var bootstrapConn = new StubNpgsqlConnection(
            "core",
            "audit_logs",
            returnsForcedRls: false
        );
        var dbOpts = new DbContextOptionsBuilder<PostgreSqlCoreDbContext>()
            .UseNpgsql(bootstrapConn)
            .Options;
        await using var dbContext = new PostgreSqlCoreDbContext(dbOpts, new DatabaseOptions());

        var target = registry
            .ResolveAllFromModel(dbContext.Model, moduleName: "Core")
            .First(t => t.RequiresRlsPolicy);

        using var liveConn = new StubNpgsqlConnection(
            target.Schema,
            target.TableName,
            returnsForcedRls: false
        );
        var liveDbOpts = new DbContextOptionsBuilder<PostgreSqlCoreDbContext>()
            .UseNpgsql(liveConn)
            .Options;
        await using var liveContext = new PostgreSqlCoreDbContext(
            liveDbOpts,
            new DatabaseOptions()
        );

        var verifier = new RlsRuntimeRoleVerifier(
            services.GetRequiredService<IServiceScopeFactory>(),
            opts,
            NullLogger<RlsRuntimeRoleVerifier>.Instance,
            environment: null,
            contextRegistry: null,
            policyRegistry: registry
        );

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            verifier.VerifyAsync(liveContext, CancellationToken.None)
        );
        Assert.Contains("SECURITY FATAL", ex.Message, StringComparison.Ordinal);
        Assert.Contains(
            $"{target.Schema}.{target.TableName}",
            ex.Message,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task RuntimeRoleVerifier_Passes_WhenPostgresTableHasEnableAndForceRls()
    {
        var services = new ServiceCollection().BuildServiceProvider();
        var opts = Microsoft.Extensions.Options.Options.Create(
            new RowLevelSecurityOptions
            {
                Enabled = true,
                EnforcementMode = RlsEnforcementMode.Enforce,
                AllowUnrestrictedRuntimeRoleInDevelopment = false,
            }
        );
        var registry = new RlsPolicyRegistry();

        using var bootstrapConn = new StubNpgsqlConnection(
            "core",
            "audit_logs",
            returnsForcedRls: true
        );
        var dbOpts = new DbContextOptionsBuilder<PostgreSqlCoreDbContext>()
            .UseNpgsql(bootstrapConn)
            .Options;
        await using var dbContext = new PostgreSqlCoreDbContext(dbOpts, new DatabaseOptions());

        var target = registry
            .ResolveAllFromModel(dbContext.Model, moduleName: "Core")
            .First(t => t.RequiresRlsPolicy);

        using var liveConn = new StubNpgsqlConnection(
            target.Schema,
            target.TableName,
            returnsForcedRls: true
        );
        var liveDbOpts = new DbContextOptionsBuilder<PostgreSqlCoreDbContext>()
            .UseNpgsql(liveConn)
            .Options;
        await using var liveContext = new PostgreSqlCoreDbContext(
            liveDbOpts,
            new DatabaseOptions()
        );

        var verifier = new RlsRuntimeRoleVerifier(
            services.GetRequiredService<IServiceScopeFactory>(),
            opts,
            NullLogger<RlsRuntimeRoleVerifier>.Instance,
            environment: null,
            contextRegistry: null,
            policyRegistry: registry
        );

        var result = await verifier.VerifyAsync(liveContext, CancellationToken.None);

        Assert.False(result.Skipped);
        Assert.False(result.HasBypassPrivilege);
        Assert.Equal("scripe_app", result.DatabasePrincipal);
    }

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

    private sealed class StaticRlsContextAccessor(RlsSessionContextSnapshot snapshot)
        : IRlsContextAccessor
    {
        public RlsSessionContextSnapshot Capture() => snapshot;
    }

    private sealed class DetachedNpgsqlTransaction : DbTransaction
    {
        protected override DbConnection? DbConnection => null;
        public override IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;

        public override void Commit() { }

        public override void Rollback() { }
    }

    private sealed class StubNpgsqlConnection(string schema, string table, bool returnsForcedRls)
        : DbConnection
    {
        private ConnectionState _state = ConnectionState.Closed;
        public List<string> ExecutedSql { get; } = [];

        [AllowNull]
        public override string ConnectionString { get; set; } =
            "Host=localhost;Database=scripe;Username=scripe_app";
        public override string Database => "scripe";
        public override string DataSource => "NpgsqlConnection";
        public override string ServerVersion => "16.0";
        public override ConnectionState State => _state;

        public override void Open() => _state = ConnectionState.Open;

        public override void Close() => _state = ConnectionState.Closed;

        public override void ChangeDatabase(string databaseName) { }

        protected override DbTransaction BeginDbTransaction(IsolationLevel il) =>
            new DetachedNpgsqlTransaction();

        protected override DbCommand CreateDbCommand() =>
            new StubNpgsqlCommand(this, schema, table, returnsForcedRls);
    }

    private sealed class StubNpgsqlCommand(
        StubNpgsqlConnection conn,
        string schema,
        string table,
        bool returnsForcedRls
    ) : DbCommand
    {
        [AllowNull]
        public override string CommandText { get; set; } = string.Empty;
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; } = CommandType.Text;
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; } = conn;
        protected override DbParameterCollection DbParameterCollection { get; } = new StubParams();
        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel() { }

        public override void Prepare() { }

        protected override DbParameter CreateDbParameter() => new StubParam();

        public override int ExecuteNonQuery()
        {
            conn.ExecutedSql.Add(CommandText);
            return 0;
        }

        public override object? ExecuteScalar()
        {
            conn.ExecutedSql.Add(CommandText);
            return null;
        }

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            conn.ExecutedSql.Add(CommandText);
            return CommandText.Contains("pg_catalog.pg_roles", StringComparison.Ordinal)
                ? new PgRoleReader()
                : new SinglePgClassRowReader(schema, table, returnsForcedRls);
        }
    }

    private sealed class PgRoleReader : DbDataReader
    {
        private bool _read;

        public override bool Read()
        {
            if (_read)
                return false;
            _read = true;
            return true;
        }

        public override string GetString(int ordinal) => "scripe_app";

        public override bool GetBoolean(int ordinal) => false;

        public override int FieldCount => 3;
        public override bool HasRows => true;
        public override bool IsClosed => false;
        public override int RecordsAffected => 0;
        public override int Depth => 0;

        public override bool NextResult() => false;

        public override bool IsDBNull(int ordinal) => false;

        public override object this[int ordinal] => GetValue(ordinal);
        public override object this[string name] => string.Empty;

        public override byte GetByte(int ordinal) => 0;

        public override long GetBytes(
            int ordinal,
            long dataOffset,
            byte[]? buffer,
            int bufferOffset,
            int length
        ) => 0;

        public override char GetChar(int ordinal) => '\0';

        public override long GetChars(
            int ordinal,
            long dataOffset,
            char[]? buffer,
            int bufferOffset,
            int length
        ) => 0;

        public override string GetDataTypeName(int ordinal) => "text";

        public override DateTime GetDateTime(int ordinal) => DateTime.MinValue;

        public override decimal GetDecimal(int ordinal) => 0;

        public override double GetDouble(int ordinal) => 0;

        public override IEnumerator GetEnumerator() => Array.Empty<object>().GetEnumerator();

        public override Type GetFieldType(int ordinal) => typeof(object);

        public override float GetFloat(int ordinal) => 0;

        public override Guid GetGuid(int ordinal) => Guid.Empty;

        public override short GetInt16(int ordinal) => 0;

        public override int GetInt32(int ordinal) => 0;

        public override long GetInt64(int ordinal) => 0;

        public override string GetName(int ordinal) => ordinal.ToString();

        public override int GetOrdinal(string name) => 0;

        public override object GetValue(int ordinal) => ordinal == 0 ? "scripe_app" : false;

        public override int GetValues(object[] values) => 0;
    }

    private sealed class SinglePgClassRowReader(string schema, string table, bool returnsForcedRls)
        : DbDataReader
    {
        private bool _read;

        public override bool Read()
        {
            if (_read)
                return false;
            _read = true;
            return true;
        }

        public override string GetString(int ordinal) => ordinal == 0 ? schema : table;

        public override bool GetBoolean(int ordinal) => ordinal == 2 || returnsForcedRls;

        public override int GetInt32(int ordinal) => returnsForcedRls ? 3 : 0;

        public override int FieldCount => 6;
        public override bool HasRows => true;
        public override bool IsClosed => false;
        public override int RecordsAffected => 0;
        public override int Depth => 0;

        public override bool NextResult() => false;

        public override bool IsDBNull(int ordinal) => false;

        public override object this[int ordinal] => GetValue(ordinal);
        public override object this[string name] => string.Empty;

        public override byte GetByte(int ordinal) => 0;

        public override long GetBytes(
            int ordinal,
            long dataOffset,
            byte[]? buffer,
            int bufferOffset,
            int length
        ) => 0;

        public override char GetChar(int ordinal) => '\0';

        public override long GetChars(
            int ordinal,
            long dataOffset,
            char[]? buffer,
            int bufferOffset,
            int length
        ) => 0;

        public override string GetDataTypeName(int ordinal) => "text";

        public override DateTime GetDateTime(int ordinal) => DateTime.MinValue;

        public override decimal GetDecimal(int ordinal) => 0;

        public override double GetDouble(int ordinal) => 0;

        public override IEnumerator GetEnumerator() => Array.Empty<object>().GetEnumerator();

        public override Type GetFieldType(int ordinal) => typeof(object);

        public override float GetFloat(int ordinal) => 0;

        public override Guid GetGuid(int ordinal) => Guid.Empty;

        public override short GetInt16(int ordinal) => 0;

        public override long GetInt64(int ordinal) => 0;

        public override string GetName(int ordinal) => ordinal.ToString();

        public override int GetOrdinal(string name) => 0;

        public override object GetValue(int ordinal) =>
            ordinal < 2 ? GetString(ordinal)
            : ordinal < 4 ? GetBoolean(ordinal)
            : 3;

        public override int GetValues(object[] values) => 0;
    }

    private sealed class StubParam : DbParameter
    {
        public override DbType DbType { get; set; }
        public override ParameterDirection Direction { get; set; }
        public override bool IsNullable { get; set; }

        [AllowNull]
        public override string ParameterName { get; set; } = string.Empty;
        public override int Size { get; set; }

        [AllowNull]
        public override string SourceColumn { get; set; } = string.Empty;
        public override bool SourceColumnNullMapping { get; set; }
        public override object? Value { get; set; }

        public override void ResetDbType() { }
    }

    private sealed class StubParams : DbParameterCollection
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
            var i = IndexOf(parameterName);
            if (i >= 0)
                _items.RemoveAt(i);
        }

        protected override DbParameter GetParameter(int index) => _items[index];

        protected override DbParameter GetParameter(string parameterName) =>
            _items[IndexOf(parameterName)];

        protected override void SetParameter(int index, DbParameter value) => _items[index] = value;

        protected override void SetParameter(string parameterName, DbParameter value) =>
            _items[IndexOf(parameterName)] = value;
    }
}
