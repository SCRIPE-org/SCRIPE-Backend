using System.Data;
using System.Data.Common;
using System.Globalization;
using Core.Infrastructure.Database;

namespace Core.Infrastructure.RowLevelSecurity;

/// <summary>
/// Provider-specific SQL probes verifying that the connected runtime database principal cannot
/// bypass Row-Level Security policies on PostgreSQL, SQL Server, or Oracle.
/// </summary>
internal static class RlsRuntimeRoleSqlProbes
{
    public static Task<RlsRoleVerificationResult> ProbeAsync(
        DbConnection connection,
        DatabaseProvider provider,
        CancellationToken ct
    ) =>
        provider switch
        {
            DatabaseProvider.PostgreSql => ProbePostgreSqlAsync(connection, ct),
            DatabaseProvider.SqlServer => ProbeSqlServerAsync(connection, ct),
            DatabaseProvider.Oracle => ProbeOracleAsync(connection, ct),
            _ => Task.FromResult(
                new RlsRoleVerificationResult(
                    Skipped: true,
                    Provider: provider,
                    DatabasePrincipal: null,
                    HasBypassPrivilege: false,
                    Detail: $"Unsupported provider '{provider}'."
                )
            ),
        };

    private static async Task<RlsRoleVerificationResult> ProbePostgreSqlAsync(
        DbConnection connection,
        CancellationToken ct
    )
    {
        const string sql = """
            /* scripe_rls_ctx */
            SELECT current_user::text, r.rolsuper, r.rolbypassrls
            FROM pg_catalog.pg_roles r
            WHERE r.rolname = current_user;
            """;

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandType = CommandType.Text;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return new RlsRoleVerificationResult(
                Skipped: false,
                Provider: DatabaseProvider.PostgreSql,
                DatabasePrincipal: null,
                HasBypassPrivilege: true,
                Detail: "Could not resolve current_user in pg_catalog.pg_roles (fail-closed)."
            );
        }

        var principal = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
        var isSuper = !reader.IsDBNull(1) && reader.GetBoolean(1);
        var bypassRls = !reader.IsDBNull(2) && reader.GetBoolean(2);
        var hasBypass = isSuper || bypassRls;

        return new RlsRoleVerificationResult(
            Skipped: false,
            Provider: DatabaseProvider.PostgreSql,
            DatabasePrincipal: principal,
            HasBypassPrivilege: hasBypass,
            Detail: hasBypass
                ? $"rolsuper={isSuper}, rolbypassrls={bypassRls}"
                : "rolsuper=false, rolbypassrls=false"
        );
    }

    private static async Task<RlsRoleVerificationResult> ProbeSqlServerAsync(
        DbConnection connection,
        CancellationToken ct
    )
    {
        const string sql = """
            /* scripe_rls_ctx */
            SELECT CAST(SUSER_SNAME() AS nvarchar(256)),
                   CAST(ISNULL(IS_SRVROLEMEMBER('sysadmin'), 0) AS int),
                   CAST(ISNULL(IS_MEMBER('db_owner'), 0) AS int),
                   CAST(ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'ALTER ANY SECURITY POLICY'), 0) AS int);
            """;

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandType = CommandType.Text;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return new RlsRoleVerificationResult(
                Skipped: false,
                Provider: DatabaseProvider.SqlServer,
                DatabasePrincipal: null,
                HasBypassPrivilege: true,
                Detail: "Could not resolve SUSER_SNAME() / sysadmin / db_owner / ALTER ANY SECURITY POLICY posture (fail-closed)."
            );
        }

        var principal = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
        var isSysAdmin =
            !reader.IsDBNull(1)
            && Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture) == 1;
        var isDbOwner =
            !reader.IsDBNull(2)
            && Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture) == 1;
        var canAlterPolicy =
            !reader.IsDBNull(3)
            && Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture) == 1;

        return new RlsRoleVerificationResult(
            Skipped: false,
            Provider: DatabaseProvider.SqlServer,
            DatabasePrincipal: principal,
            HasBypassPrivilege: isSysAdmin || isDbOwner || canAlterPolicy,
            Detail: $"sysadmin={isSysAdmin}, db_owner={isDbOwner}, alter_any_security_policy={canAlterPolicy}"
        );
    }

    private static async Task<RlsRoleVerificationResult> ProbeOracleAsync(
        DbConnection connection,
        CancellationToken ct
    )
    {
        const string sql = """
            /* scripe_rls_ctx */
            SELECT USER,
                   CASE WHEN EXISTS (
                       SELECT 1 FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY'
                   ) THEN 1 ELSE 0 END
            FROM DUAL
            """;

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandType = CommandType.Text;

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return new RlsRoleVerificationResult(
                Skipped: false,
                Provider: DatabaseProvider.Oracle,
                DatabasePrincipal: null,
                HasBypassPrivilege: true,
                Detail: "Could not resolve Oracle USER / SESSION_PRIVS (fail-closed)."
            );
        }

        var principal = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
        var hasExempt =
            !reader.IsDBNull(1)
            && Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture) == 1;

        return new RlsRoleVerificationResult(
            Skipped: false,
            Provider: DatabaseProvider.Oracle,
            DatabasePrincipal: principal,
            HasBypassPrivilege: hasExempt,
            Detail: hasExempt
                ? "SESSION_PRIVS contains EXEMPT ACCESS POLICY"
                : "EXEMPT ACCESS POLICY not granted"
        );
    }
}
