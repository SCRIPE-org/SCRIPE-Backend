using System.Data;
using System.Data.Common;
using System.Globalization;
using Core.Domain.Entities;
using Core.Infrastructure.Database;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Verification;

/// <summary>
/// Low-level parameterized SQL helpers for inserting and counting temporary rolled-back synthetic
/// canary rows across PostgreSQL, SQL Server, and Oracle.
/// </summary>
internal static class RlsSyntheticCanaryExecutor
{
    public static async Task InsertRowAsync(
        DbConnection conn,
        DbTransaction tx,
        RlsSyntheticCanaryTarget target,
        Guid rowId,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var fullTable = QuoteFullTable(target.Provider, target.Schema, target.TableName);
        var pPrefix = target.Provider == DatabaseProvider.Oracle ? ":" : "@";
        var nowUtc = DateTime.UtcNow;

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandType = CommandType.Text;
        EnableOracleBindByNameIfNeeded(cmd, target.Provider);

        if (target.IsSequenceCounter)
        {
            var cId = QuoteCol(target.Provider, target.Columns["Id"]);
            var cTid = QuoteCol(target.Provider, target.Columns["TenantId"]);
            var cSeq = QuoteCol(target.Provider, target.Columns["SequenceKey"]);
            var cPer = QuoteCol(target.Provider, target.Columns["PeriodKey"]);
            var cLast = QuoteCol(target.Provider, target.Columns["LastNumber"]);
            var cUpd = QuoteCol(target.Provider, target.Columns["UpdatedAtUtc"]);

            cmd.CommandText =
                $"INSERT INTO {fullTable} ({cId}, {cTid}, {cSeq}, {cPer}, {cLast}, {cUpd}) "
                + $"VALUES ({pPrefix}id, {pPrefix}tid, {pPrefix}seq, {pPrefix}per, {pPrefix}last, {pPrefix}upd)";

            AddCanaryGuidParam(cmd, target.Provider, "id", rowId);
            AddCanaryGuidParam(cmd, target.Provider, "tid", tenantId);
            AddCanaryParam(cmd, target.Provider, "seq", $"RLS_CANARY_{rowId:N}");
            AddCanaryParam(cmd, target.Provider, "per", "CANARY");
            AddCanaryParam(cmd, target.Provider, "last", 1L);
            AddCanaryParam(cmd, target.Provider, "upd", nowUtc);
        }
        else
        {
            var cId = QuoteCol(target.Provider, target.Columns["Id"]);
            var cTid = QuoteCol(target.Provider, target.Columns["TenantId"]);
            var cActor = QuoteCol(target.Provider, target.Columns["ActorKey"]);
            var cOp = QuoteCol(target.Provider, target.Columns["Operation"]);
            var cKey = QuoteCol(target.Provider, target.Columns["KeyHash"]);
            var cPay = QuoteCol(target.Provider, target.Columns["PayloadHash"]);
            var cStat = QuoteCol(target.Provider, target.Columns["Status"]);
            var cEnc = QuoteCol(target.Provider, target.Columns["IsEncrypted"]);
            var cCreated = QuoteCol(target.Provider, target.Columns["CreatedAtUtc"]);
            var cExpires = QuoteCol(target.Provider, target.Columns["ExpiresAtUtc"]);

            cmd.CommandText =
                $"INSERT INTO {fullTable} ({cId}, {cTid}, {cActor}, {cOp}, {cKey}, {cPay}, {cStat}, {cEnc}, {cCreated}, {cExpires}) "
                + $"VALUES ({pPrefix}id, {pPrefix}tid, {pPrefix}actor, {pPrefix}op, {pPrefix}keyh, {pPrefix}payh, {pPrefix}stat, {pPrefix}enc, {pPrefix}created, {pPrefix}expires)";

            AddCanaryGuidParam(cmd, target.Provider, "id", rowId);
            AddCanaryGuidParam(cmd, target.Provider, "tid", tenantId);
            AddCanaryParam(cmd, target.Provider, "actor", "rls-canary");
            AddCanaryParam(cmd, target.Provider, "op", "RlsCanaryProbe");
            AddCanaryParam(cmd, target.Provider, "keyh", rowId.ToString("N"));
            AddCanaryParam(cmd, target.Provider, "payh", rowId.ToString("N"));
            AddCanaryParam(cmd, target.Provider, "stat", (short)IdempotencyReceiptStatus.Completed);
            AddCanaryParam(
                cmd,
                target.Provider,
                "enc",
                target.Provider == DatabaseProvider.Oracle ? 0 : false
            );
            AddCanaryParam(cmd, target.Provider, "created", nowUtc);
            AddCanaryParam(cmd, target.Provider, "expires", nowUtc.AddMinutes(5));
        }

        await cmd.ExecuteNonQueryAsync(ct);
    }

    public static async Task<long> CountRowAsync(
        DbConnection conn,
        DbTransaction tx,
        RlsSyntheticCanaryTarget target,
        Guid rowId,
        CancellationToken ct
    )
    {
        var fullTable = QuoteFullTable(target.Provider, target.Schema, target.TableName);
        var cId = QuoteCol(target.Provider, target.Columns["Id"]);
        var pPrefix = target.Provider == DatabaseProvider.Oracle ? ":" : "@";

        await using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandType = CommandType.Text;
        EnableOracleBindByNameIfNeeded(cmd, target.Provider);
        cmd.CommandText = $"SELECT COUNT(*) FROM {fullTable} WHERE {cId} = {pPrefix}id";
        AddCanaryGuidParam(cmd, target.Provider, "id", rowId);

        var scalar = await cmd.ExecuteScalarAsync(ct);
        return scalar is null or DBNull
            ? 0L
            : Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
    }

    public static string QuoteFullTable(DatabaseProvider provider, string schema, string table) =>
        provider switch
        {
            DatabaseProvider.PostgreSql =>
                $"{RlsDdlIdentifierHelper.QuotePg(schema)}.{RlsDdlIdentifierHelper.QuotePg(table)}",
            DatabaseProvider.SqlServer =>
                $"{RlsDdlIdentifierHelper.QuoteSqlServer(schema)}.{RlsDdlIdentifierHelper.QuoteSqlServer(table)}",
            DatabaseProvider.Oracle =>
                $"{RlsDdlIdentifierHelper.QuoteOracle(schema)}.{RlsDdlIdentifierHelper.QuoteOracle(table)}",
            _ => throw new NotSupportedException($"Unsupported provider '{provider}'."),
        };

    public static string QuoteCol(DatabaseProvider provider, string col) =>
        provider switch
        {
            DatabaseProvider.PostgreSql => RlsDdlIdentifierHelper.QuotePg(col),
            DatabaseProvider.SqlServer => RlsDdlIdentifierHelper.QuoteSqlServer(col),
            DatabaseProvider.Oracle => RlsDdlIdentifierHelper.QuoteOracle(col),
            _ => throw new NotSupportedException($"Unsupported provider '{provider}'."),
        };

    private static void AddCanaryGuidParam(
        DbCommand cmd,
        DatabaseProvider provider,
        string name,
        Guid value
    )
    {
        var p = cmd.CreateParameter();
        p.ParameterName = provider == DatabaseProvider.Oracle ? name : "@" + name;
        p.Value = provider == DatabaseProvider.Oracle ? value.ToByteArray() : value;
        cmd.Parameters.Add(p);
    }

    private static void AddCanaryParam(
        DbCommand cmd,
        DatabaseProvider provider,
        string name,
        object value
    )
    {
        var p = cmd.CreateParameter();
        p.ParameterName = provider == DatabaseProvider.Oracle ? name : "@" + name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }

    private static void EnableOracleBindByNameIfNeeded(DbCommand cmd, DatabaseProvider provider)
    {
        if (provider != DatabaseProvider.Oracle)
            return;

        var prop = cmd.GetType().GetProperty("BindByName");
        if (prop is not null && prop.CanWrite && prop.PropertyType == typeof(bool))
        {
            prop.SetValue(cmd, true);
        }
    }
}
