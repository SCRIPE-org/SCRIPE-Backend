using System.Data;
using System.Data.Common;
using Core.Application.RowLevelSecurity;
using Core.Infrastructure.Database;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Constructs parameterized <see cref="DbCommand"/> instances that apply or clear Row-Level Security
/// session context across PostgreSQL, SQL Server, and Oracle connections.
/// </summary>
internal static class RlsProviderCommandFactory
{
    public static DbCommand BuildApplyCommand(
        DbConnection connection,
        DbTransaction? transaction,
        DatabaseProvider provider,
        RlsSessionContextSnapshot snapshot
    )
    {
        var platStr = snapshot.IsPlatformScope ? "true" : "false";
        var bypassStr = RlsProviderSqlAdapter.ShouldStampBypass(snapshot) ? "true" : "false";

        switch (provider)
        {
            case DatabaseProvider.PostgreSql:
            {
                var cmd = RlsProviderSqlAdapter.CreateTextCommand(
                    connection,
                    RlsProviderSqlAdapter.PostgreSqlApplySql,
                    transaction
                );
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
                    RlsProviderSqlAdapter.FormatAllowedTenantIdsCsv(snapshot.AllowedTenantIds)
                );
                AddStringParameter(cmd, "@plat", platStr);
                AddStringParameter(cmd, "@bypass", bypassStr);
                return cmd;
            }

            case DatabaseProvider.SqlServer:
            {
                var cmd = RlsProviderSqlAdapter.CreateTextCommand(
                    connection,
                    RlsProviderSqlAdapter.SqlServerApplySql,
                    transaction
                );
                AddNullableStringParameter(cmd, "@tid", snapshot.EffectiveTenantId?.ToString("D"));
                AddNullableStringParameter(cmd, "@htid", snapshot.HomeTenantId?.ToString("D"));
                var sqlAllowed = RlsProviderSqlAdapter.FormatAllowedTenantIdsCsv(
                    snapshot.AllowedTenantIds
                );
                AddNullableStringParameter(
                    cmd,
                    "@atids",
                    string.IsNullOrEmpty(sqlAllowed) ? null : sqlAllowed
                );
                AddStringParameter(cmd, "@plat", platStr);
                AddStringParameter(cmd, "@bypass", bypassStr);
                return cmd;
            }

            case DatabaseProvider.Oracle:
            {
                var cmd = RlsProviderSqlAdapter.CreateTextCommand(
                    connection,
                    RlsProviderSqlAdapter.OracleApplySql,
                    transaction
                );
                EnableOracleBindByName(cmd);
                AddNullableStringParameter(
                    cmd,
                    "tid_hex",
                    snapshot.EffectiveTenantId.HasValue
                        ? RlsProviderSqlAdapter.ToOracleRaw16Hex(snapshot.EffectiveTenantId.Value)
                        : null
                );
                AddNullableStringParameter(
                    cmd,
                    "htid_hex",
                    snapshot.HomeTenantId.HasValue
                        ? RlsProviderSqlAdapter.ToOracleRaw16Hex(snapshot.HomeTenantId.Value)
                        : null
                );
                var oracleAllowed = RlsProviderSqlAdapter.FormatAllowedTenantIdsOracleHexCsv(
                    snapshot.AllowedTenantIds
                );
                AddNullableStringParameter(
                    cmd,
                    "atids_hex",
                    string.IsNullOrEmpty(oracleAllowed) ? null : oracleAllowed
                );
                AddStringParameter(cmd, "plat", platStr);
                AddStringParameter(cmd, "bypass", bypassStr);
                return cmd;
            }

            default:
                throw new NotSupportedException($"Unsupported RLS database provider '{provider}'.");
        }
    }

    public static DbCommand? BuildClearCommand(DbConnection connection, DatabaseProvider provider)
    {
        var sql = provider switch
        {
            DatabaseProvider.SqlServer => RlsProviderSqlAdapter.SqlServerClearSql,
            DatabaseProvider.Oracle => RlsProviderSqlAdapter.OracleClearSql,
            _ => null,
        };

        return sql is null ? null : RlsProviderSqlAdapter.CreateTextCommand(connection, sql);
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
