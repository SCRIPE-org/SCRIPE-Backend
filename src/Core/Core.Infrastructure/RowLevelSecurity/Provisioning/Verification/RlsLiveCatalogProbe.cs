using System.Data.Common;
using System.Globalization;
using Core.Infrastructure.Database;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Verification;

/// <summary>
/// Queries live PostgreSQL (<c>pg_class</c>/<c>pg_policy</c>), SQL Server (<c>sys.security_policies</c>),
/// and Oracle (<c>ALL_POLICIES</c>/<c>ALL_SOURCE</c>) catalogs to evaluate table-level RLS enforcement.
/// </summary>
internal static class RlsLiveCatalogProbe
{
    public static string BuildTableLookupKey(string schema, string table) =>
        $"{schema.Trim()}.{table.Trim()}";

    public static async Task<Dictionary<string, RlsLiveTableState>> QueryLiveTableStatesAsync(
        DbConnection connection,
        DatabaseProvider provider,
        IReadOnlyList<ResolvedRlsTableSpec> requiredTables,
        CancellationToken ct
    )
    {
        var result = new Dictionary<string, RlsLiveTableState>(StringComparer.OrdinalIgnoreCase);
        if (requiredTables.Count == 0)
        {
            return result;
        }

        switch (provider)
        {
            case DatabaseProvider.PostgreSql:
                await QueryPostgresAsync(connection, requiredTables, result, ct);
                break;
            case DatabaseProvider.SqlServer:
                await QuerySqlServerAsync(connection, result, ct);
                break;
            case DatabaseProvider.Oracle:
                await QueryOracleAsync(connection, result, ct);
                break;
        }

        return result;
    }

    private static async Task QueryPostgresAsync(
        DbConnection connection,
        IReadOnlyList<ResolvedRlsTableSpec> requiredTables,
        Dictionary<string, RlsLiveTableState> result,
        CancellationToken ct
    )
    {
        var schemas = requiredTables
            .Select(t => t.Schema)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        const string sql = """
            /* scripe_rls_ctx */
            SELECT
                n.nspname::text AS schema_name,
                c.relname::text AS table_name,
                c.relrowsecurity AS rls_enabled,
                c.relforcerowsecurity AS rls_forced,
                (
                    SELECT COUNT(*)::int
                    FROM pg_catalog.pg_policy p
                    WHERE p.polrelid = c.oid
                ) AS policy_count,
                (
                    SELECT COUNT(*)::int
                    FROM pg_catalog.pg_policy p
                    WHERE p.polrelid = c.oid
                      AND (
                          (p.polcmd IN ('a', 'w') AND pg_catalog.pg_get_expr(p.polwithcheck, p.polrelid) IS DISTINCT FROM 'true')
                          OR (p.polcmd = 'd' AND pg_catalog.pg_get_expr(p.polqual, p.polrelid) IS DISTINCT FROM 'true')
                      )
                ) AS enforcing_write_policy_count
            FROM pg_catalog.pg_class c
            INNER JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
            WHERE c.relkind IN ('r', 'p')
              AND n.nspname = ANY(@schemas);
            """;

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        var param = cmd.CreateParameter();
        param.ParameterName = "@schemas";
        param.Value = schemas;
        cmd.Parameters.Add(param);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var schema = reader.GetString(0);
            var table = reader.GetString(1);
            var enabled = reader.GetBoolean(2);
            var forced = reader.GetBoolean(3);
            var policyCount = reader.GetInt32(4);
            var enforcingWriteCount = reader.GetInt32(5);
            var writeProtected = enforcingWriteCount >= 3;
            var detail =
                !enabled || !forced || policyCount == 0 || !writeProtected
                    ? $"rls={enabled}, force={forced}, policies={policyCount}, enforcingWrites={enforcingWriteCount}"
                    : null;

            result[BuildTableLookupKey(schema, table)] = new RlsLiveTableState(
                enabled,
                forced,
                policyCount,
                writeProtected,
                detail
            );
        }
    }

    private static async Task QuerySqlServerAsync(
        DbConnection connection,
        Dictionary<string, RlsLiveTableState> result,
        CancellationToken ct
    )
    {
        const string sql = """
            /* scripe_rls_ctx */
            SELECT
                s.name AS schema_name,
                t.name AS table_name,
                COUNT(CASE WHEN pol.is_enabled = 1 AND pol.is_schema_bound = 1 THEN sp.security_predicate_id END) AS predicate_count,
                MAX(CASE WHEN pol.is_enabled = 1 THEN 1 ELSE 0 END) AS policy_enabled,
                MAX(CASE WHEN pol.is_enabled = 1 AND pol.is_schema_bound = 1 THEN 1 ELSE 0 END) AS schema_bound,
                COUNT(CASE WHEN pol.is_enabled = 1 AND pol.is_schema_bound = 1 AND sp.predicate_type_desc = N'FILTER' THEN 1 END) AS filter_count,
                COUNT(CASE WHEN pol.is_enabled = 1 AND pol.is_schema_bound = 1 AND sp.predicate_type_desc = N'BLOCK' THEN 1 END) AS block_count
            FROM sys.tables t
            INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
            LEFT JOIN sys.security_predicates sp ON sp.target_object_id = t.object_id
            LEFT JOIN sys.security_policies pol ON pol.object_id = sp.object_id
            GROUP BY s.name, t.name;
            """;

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var schema = reader.GetString(0);
            var table = reader.GetString(1);
            var predCount = Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            var enabled = Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture) == 1;
            var schemaBound =
                Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture) == 1;
            var filterCount = Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture);
            var blockCount = Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture);
            var writeProtected = schemaBound && blockCount >= 4;
            var rlsEnabled = enabled && filterCount > 0;
            var rlsForced = rlsEnabled && writeProtected;
            var detail =
                !rlsEnabled || !rlsForced
                    ? $"enabled={enabled}, schemaBound={schemaBound}, filters={filterCount}, blocks={blockCount}"
                    : null;

            result[BuildTableLookupKey(schema, table)] = new RlsLiveTableState(
                RlsEnabled: rlsEnabled,
                RlsForced: rlsForced,
                PolicyCount: predCount,
                WriteProtected: writeProtected,
                DiagnosticDetail: detail
            );
        }
    }

    private static async Task QueryOracleAsync(
        DbConnection connection,
        Dictionary<string, RlsLiveTableState> result,
        CancellationToken ct
    )
    {
        const string sql = """
            /* scripe_rls_ctx */
            SELECT
                t.OWNER AS schema_name,
                t.TABLE_NAME AS table_name,
                COUNT(p.POLICY_NAME) AS policy_count,
                COUNT(
                    CASE
                        WHEN (p.INS = 'YES' OR p.UPD = 'YES' OR p.DEL = 'YES')
                         AND p.POLICY_NAME NOT LIKE 'RLS_PA_%'
                         AND p.FUNCTION NOT LIKE 'F_RLA_%'
                         AND NOT EXISTS (
                             SELECT 1
                             FROM ALL_SOURCE src
                             WHERE src.OWNER = p.PF_OWNER
                               AND src.NAME = p.FUNCTION
                               AND src.TYPE = 'FUNCTION'
                               AND REGEXP_LIKE(src.TEXT, 'RETURN\s+''\s*1\s*=\s*1\s*''\s*;', 'i')
                         )
                        THEN 1
                    END
                ) AS enforcing_write_policy_count
            FROM ALL_TABLES t
            LEFT JOIN ALL_POLICIES p
              ON p.OBJECT_OWNER = t.OWNER
             AND p.OBJECT_NAME = t.TABLE_NAME
             AND p.ENABLE = 'YES'
            GROUP BY t.OWNER, t.TABLE_NAME
            """;

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var schema = reader.GetString(0);
            var table = reader.GetString(1);
            var count = Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            var enforcingWrites = Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture);
            var writeProtected = enforcingWrites > 0;
            var rlsEnabled = count > 0;
            var rlsForced = rlsEnabled && writeProtected;
            var detail = !rlsForced
                ? $"policies={count}, enforcingWritePolicies={enforcingWrites} (audit allow-all '1 = 1' or missing write VPD policy)"
                : null;

            result[BuildTableLookupKey(schema, table)] = new RlsLiveTableState(
                RlsEnabled: rlsEnabled,
                RlsForced: rlsForced,
                PolicyCount: count,
                WriteProtected: writeProtected,
                DiagnosticDetail: detail
            );
        }
    }
}
