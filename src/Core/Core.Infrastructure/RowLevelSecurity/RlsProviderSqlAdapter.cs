using System.Data;
using System.Data.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Provider-specific SQL adapter that stamps and clears Row-Level Security session context
/// across PostgreSQL, SQL Server, and Oracle using 100% parameterized statements.
/// </summary>
public static class RlsProviderSqlAdapter
{
    /// <summary>
    /// Internal SQL marker prepended to all RLS context commands to prevent interceptor re-entrancy.
    /// </summary>
    internal const string InternalCommandMarker = "/* scripe_rls_ctx */";

    private static readonly AsyncLocal<int> _reentrancyDepth = new();

    /// <summary>
    /// PostgreSQL transaction-local GUC stamping statement (<c>is_local = true</c> always for Supavisor :6543 safety).
    /// </summary>
    public const string PostgreSqlApplySql =
        InternalCommandMarker
        + " SELECT pg_catalog.set_config('app.current_tenant_id', @tid, true), "
        + "pg_catalog.set_config('app.home_tenant_id', @htid, true), "
        + "pg_catalog.set_config('app.allowed_tenant_ids', @atids, true), "
        + "pg_catalog.set_config('app.is_platform_scope', @plat, true), "
        + "pg_catalog.set_config('app.rls_bypass', @bypass, true);";

    /// <summary>
    /// SQL Server <c>sp_set_session_context</c> stamping batch.
    /// </summary>
    public const string SqlServerApplySql =
        InternalCommandMarker
        + " EXEC sys.sp_set_session_context @key = N'scripe_tenant_id', @value = @tid, @read_only = 0; "
        + "EXEC sys.sp_set_session_context @key = N'scripe_home_tenant_id', @value = @htid, @read_only = 0; "
        + "EXEC sys.sp_set_session_context @key = N'scripe_allowed_tenant_ids', @value = @atids, @read_only = 0; "
        + "EXEC sys.sp_set_session_context @key = N'scripe_is_platform_scope', @value = @plat, @read_only = 0; "
        + "EXEC sys.sp_set_session_context @key = N'scripe_rls_bypass', @value = @bypass, @read_only = 0;";

    /// <summary>
    /// SQL Server unconditional session-context reset batch executed before returning connections to the pool.
    /// </summary>
    public const string SqlServerClearSql =
        InternalCommandMarker
        + " EXEC sys.sp_set_session_context @key = N'scripe_tenant_id', @value = NULL, @read_only = 0; "
        + "EXEC sys.sp_set_session_context @key = N'scripe_home_tenant_id', @value = NULL, @read_only = 0; "
        + "EXEC sys.sp_set_session_context @key = N'scripe_allowed_tenant_ids', @value = NULL, @read_only = 0; "
        + "EXEC sys.sp_set_session_context @key = N'scripe_is_platform_scope', @value = NULL, @read_only = 0; "
        + "EXEC sys.sp_set_session_context @key = N'scripe_rls_bypass', @value = NULL, @read_only = 0;";

    /// <summary>
    /// Oracle VPD application-context stamping PL/SQL block using ODP.NET mixed-endian <c>RAW(16)</c> hex strings.
    /// Relies on the <c>PUBLIC SYNONYM SCRIPE_RLS_PKG</c> (or runtime user synonym) provisioned by
    /// <see cref="Provisioning.RlsPolicyProvisioner"/> so least-privilege <c>SCRIPE_APP</c> can invoke it cleanly.
    /// </summary>
    public const string OracleApplySql =
        InternalCommandMarker
        + " BEGIN SCRIPE_RLS_PKG.SET_CONTEXT(:tid_hex, :htid_hex, :atids_hex, :plat, :bypass); END;";

    /// <summary>
    /// Oracle VPD application-context reset PL/SQL block executed before returning connections to the pool.
    /// </summary>
    public const string OracleClearSql =
        InternalCommandMarker + " BEGIN SCRIPE_RLS_PKG.CLEAR_CONTEXT; END;";

    /// <summary>
    /// Determines whether the supplied snapshot activates database-level <c>rls_bypass</c>.
    /// All audited write/read elevations (including <see cref="RlsElevationReason.AuditWrite"/> and
    /// <see cref="RlsElevationReason.IdentityResolution"/>) stamp bypass, whereas
    /// <see cref="RlsElevationReason.None"/> and read-only <see cref="RlsElevationReason.HierarchyRead"/> NEVER do.
    /// </summary>
    public static bool ShouldStampBypass(RlsSessionContextSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.IsBypassActive
            && snapshot.ElevationReason != RlsElevationReason.None
            && snapshot.ElevationReason != RlsElevationReason.HierarchyRead;
    }

    /// <summary>
    /// Gets a value indicating whether an internal RLS stamping or clearing command is currently executing
    /// on the current async call chain.
    /// </summary>
    internal static bool IsReentrancyActive => _reentrancyDepth.Value > 0;

    /// <summary>
    /// Determines whether the given <see cref="DbCommand"/> is an internal RLS context or probe command
    /// that must never be recursively intercepted.
    /// </summary>
    public static bool IsInternalRlsCommand(DbCommand command)
    {
        var sql = command.CommandText;
        if (string.IsNullOrWhiteSpace(sql))
            return false;

        return sql.Contains(InternalCommandMarker, StringComparison.Ordinal)
            || sql.Contains("pg_catalog.set_config('app.", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("sp_set_session_context", StringComparison.OrdinalIgnoreCase)
            || sql.Contains("SCRIPE_RLS_PKG.", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Resolves the relational <see cref="DatabaseProvider"/> for an active connection and optional <see cref="DbContext"/>.
    /// Returns <c>null</c> for non-RLS providers such as InMemory and SQLite.
    /// </summary>
    public static DatabaseProvider? ResolveProvider(
        DbConnection? connection,
        DbContext? context = null
    )
    {
        var providerName = context?.Database.ProviderName;
        if (!string.IsNullOrWhiteSpace(providerName))
        {
            if (providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
                return DatabaseProvider.PostgreSql;
            if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
                return DatabaseProvider.SqlServer;
            if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
                return DatabaseProvider.Oracle;
            if (
                providerName.Contains("Sqlite", StringComparison.OrdinalIgnoreCase)
                || providerName.Contains("InMemory", StringComparison.OrdinalIgnoreCase)
            )
            {
                return null;
            }
        }

        var connTypeName = connection?.GetType().FullName;
        if (string.IsNullOrWhiteSpace(connTypeName))
            return null;

        if (connTypeName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
            return DatabaseProvider.PostgreSql;
        if (
            connTypeName.Contains("SqlConnection", StringComparison.OrdinalIgnoreCase)
            || connTypeName.Contains("SqlClient", StringComparison.OrdinalIgnoreCase)
        )
        {
            return DatabaseProvider.SqlServer;
        }
        if (connTypeName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
            return DatabaseProvider.Oracle;

        return null;
    }

    /// <summary>
    /// Converts a .NET <see cref="Guid"/> into the uppercase hexadecimal string matching ODP.NET's
    /// mixed-endian <c>RAW(16)</c> byte layout (<see cref="Guid.ToByteArray"/>).
    /// </summary>
    /// <param name="guid">The GUID to convert.</param>
    /// <returns>32-character uppercase hex string matching Oracle <c>RAW(16)</c> storage.</returns>
    public static string ToOracleRaw16Hex(Guid guid) => Convert.ToHexString(guid.ToByteArray());

    /// <summary>
    /// Formats a list of allowed tenant GUIDs as a canonical comma-separated RFC 4122 UUID list
    /// for PostgreSQL and SQL Server.
    /// </summary>
    public static string FormatAllowedTenantIdsCsv(IReadOnlyList<Guid> allowedTenantIds)
    {
        if (allowedTenantIds is not { Count: > 0 })
            return string.Empty;

        return string.Join(
            ',',
            allowedTenantIds
                .Where(id => id != Guid.Empty)
                .Distinct()
                .OrderBy(id => id)
                .Select(id => id.ToString("D"))
        );
    }

    /// <summary>
    /// Formats a list of allowed tenant GUIDs as a canonical comma-separated ODP.NET <c>RAW(16)</c>
    /// mixed-endian hex list for Oracle VPD.
    /// </summary>
    public static string FormatAllowedTenantIdsOracleHexCsv(IReadOnlyList<Guid> allowedTenantIds)
    {
        if (allowedTenantIds is not { Count: > 0 })
            return string.Empty;

        return string.Join(
            ',',
            allowedTenantIds
                .Where(id => id != Guid.Empty)
                .Distinct()
                .OrderBy(id => id)
                .Select(ToOracleRaw16Hex)
        );
    }

    /// <summary>
    /// Synchronously stamps the RLS session context onto <paramref name="connection"/>
    /// (and <paramref name="transaction"/> when present) for the given provider.
    /// </summary>
    public static void ApplyContext(
        DbConnection connection,
        DbTransaction? transaction,
        DatabaseProvider provider,
        RlsSessionContextSnapshot snapshot
    )
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(snapshot);

        _reentrancyDepth.Value++;
        try
        {
            using var cmd = BuildApplyCommand(connection, transaction, provider, snapshot);
            cmd.ExecuteNonQuery();
        }
        finally
        {
            _reentrancyDepth.Value--;
        }
    }

    /// <summary>
    /// Asynchronously stamps the RLS session context onto <paramref name="connection"/>
    /// (and <paramref name="transaction"/> when present) for the given provider.
    /// </summary>
    public static async Task ApplyContextAsync(
        DbConnection connection,
        DbTransaction? transaction,
        DatabaseProvider provider,
        RlsSessionContextSnapshot snapshot,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(snapshot);

        _reentrancyDepth.Value++;
        try
        {
            await using var cmd = BuildApplyCommand(connection, transaction, provider, snapshot);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            _reentrancyDepth.Value--;
        }
    }

    /// <summary>
    /// Synchronously clears connection-scoped RLS session context for SQL Server and Oracle
    /// prior to returning a physical connection to the pool. No-op for PostgreSQL because
    /// PostgreSQL context is strictly transaction-local (<c>is_local = true</c>).
    /// </summary>
    public static void ClearContext(DbConnection connection, DatabaseProvider provider)
    {
        ArgumentNullException.ThrowIfNull(connection);

        if (provider == DatabaseProvider.PostgreSql || connection.State != ConnectionState.Open)
            return;

        _reentrancyDepth.Value++;
        try
        {
            using var cmd = BuildClearCommand(connection, provider);
            if (cmd is not null)
            {
                cmd.ExecuteNonQuery();
            }
        }
        finally
        {
            _reentrancyDepth.Value--;
        }
    }

    /// <summary>
    /// Asynchronously clears connection-scoped RLS session context for SQL Server and Oracle
    /// prior to returning a physical connection to the pool. No-op for PostgreSQL because
    /// PostgreSQL context is strictly transaction-local (<c>is_local = true</c>).
    /// </summary>
    public static async Task ClearContextAsync(
        DbConnection connection,
        DatabaseProvider provider,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(connection);

        if (provider == DatabaseProvider.PostgreSql || connection.State != ConnectionState.Open)
            return;

        _reentrancyDepth.Value++;
        try
        {
            await using var cmd = BuildClearCommand(connection, provider);
            if (cmd is not null)
            {
                await cmd.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        finally
        {
            _reentrancyDepth.Value--;
        }
    }

    private static DbCommand BuildApplyCommand(
        DbConnection connection,
        DbTransaction? transaction,
        DatabaseProvider provider,
        RlsSessionContextSnapshot snapshot
    )
    {
        var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandType = CommandType.Text;

        var platStr = snapshot.IsPlatformScope ? "true" : "false";
        var isBypass = ShouldStampBypass(snapshot);
        var bypassStr = isBypass ? "true" : "false";

        switch (provider)
        {
            case DatabaseProvider.PostgreSql:
                cmd.CommandText = PostgreSqlApplySql;
                AddStringParameter(
                    cmd,
                    "@tid",
                    snapshot.EffectiveTenantId?.ToString("D") ?? string.Empty
                );
                AddStringParameter(
                    cmd,
                    "@htid",
                    snapshot.HomeTenantId?.ToString("D") ?? string.Empty
                );
                AddStringParameter(
                    cmd,
                    "@atids",
                    FormatAllowedTenantIdsCsv(snapshot.AllowedTenantIds)
                );
                AddStringParameter(cmd, "@plat", platStr);
                AddStringParameter(cmd, "@bypass", bypassStr);
                break;

            case DatabaseProvider.SqlServer:
                cmd.CommandText = SqlServerApplySql;
                AddNullableStringParameter(cmd, "@tid", snapshot.EffectiveTenantId?.ToString("D"));
                AddNullableStringParameter(cmd, "@htid", snapshot.HomeTenantId?.ToString("D"));
                var sqlAllowed = FormatAllowedTenantIdsCsv(snapshot.AllowedTenantIds);
                AddNullableStringParameter(
                    cmd,
                    "@atids",
                    string.IsNullOrEmpty(sqlAllowed) ? null : sqlAllowed
                );
                AddStringParameter(cmd, "@plat", platStr);
                AddStringParameter(cmd, "@bypass", bypassStr);
                break;

            case DatabaseProvider.Oracle:
                cmd.CommandText = OracleApplySql;
                EnableOracleBindByName(cmd);
                AddNullableStringParameter(
                    cmd,
                    "tid_hex",
                    snapshot.EffectiveTenantId.HasValue
                        ? ToOracleRaw16Hex(snapshot.EffectiveTenantId.Value)
                        : null
                );
                AddNullableStringParameter(
                    cmd,
                    "htid_hex",
                    snapshot.HomeTenantId.HasValue
                        ? ToOracleRaw16Hex(snapshot.HomeTenantId.Value)
                        : null
                );
                var oracleAllowed = FormatAllowedTenantIdsOracleHexCsv(snapshot.AllowedTenantIds);
                AddNullableStringParameter(
                    cmd,
                    "atids_hex",
                    string.IsNullOrEmpty(oracleAllowed) ? null : oracleAllowed
                );
                AddStringParameter(cmd, "plat", platStr);
                AddStringParameter(cmd, "bypass", bypassStr);
                break;

            default:
                throw new NotSupportedException($"Unsupported RLS database provider '{provider}'.");
        }

        return cmd;
    }

    private static DbCommand? BuildClearCommand(
        DbConnection connection,
        DatabaseProvider provider
    )
    {
        var sql = provider switch
        {
            DatabaseProvider.SqlServer => SqlServerClearSql,
            DatabaseProvider.Oracle => OracleClearSql,
            _ => null,
        };

        if (sql is null)
            return null;

        var cmd = connection.CreateCommand();
        cmd.CommandType = CommandType.Text;
        cmd.CommandText = sql;
        return cmd;
    }

    private static void AddStringParameter(DbCommand cmd, string name, string value)
    {
        var param = cmd.CreateParameter();
        param.ParameterName = name;
        param.DbType = DbType.String;
        param.Size = Math.Max(value.Length, 1);
        param.Value = value;
        cmd.Parameters.Add(param);
    }

    private static void AddNullableStringParameter(DbCommand cmd, string name, string? value)
    {
        var param = cmd.CreateParameter();
        param.ParameterName = name;
        param.DbType = DbType.String;
        param.Size = value is not null ? Math.Max(value.Length, 1) : 1;
        param.Value = (object?)value ?? DBNull.Value;
        cmd.Parameters.Add(param);
    }

    private static void EnableOracleBindByName(DbCommand cmd)
    {
        var prop = cmd.GetType().GetProperty("BindByName");
        if (prop is not null && prop.CanWrite && prop.PropertyType == typeof(bool))
        {
            prop.SetValue(cmd, true);
        }
    }
}
