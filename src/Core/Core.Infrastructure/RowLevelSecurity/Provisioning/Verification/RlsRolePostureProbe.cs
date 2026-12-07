using System.Data.Common;
using System.Globalization;
using Core.Infrastructure.Database;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning.Verification;

/// <summary>
/// Probes the connected runtime database principal on PostgreSQL, SQL Server, and Oracle to confirm
/// it lacks superuser / RLS-bypass privileges.
/// </summary>
internal static class RlsRolePostureProbe
{
    public static async Task<RlsRolePostureReport> ProbeRuntimeRoleAsync(
        DbConnection connection,
        DatabaseProvider provider,
        CancellationToken ct
    ) =>
        provider switch
        {
            DatabaseProvider.PostgreSql => await ProbePostgresAsync(connection, provider, ct),
            DatabaseProvider.SqlServer => await ProbeSqlServerAsync(connection, provider, ct),
            DatabaseProvider.Oracle => await ProbeOracleAsync(connection, provider, ct),
            _ => new RlsRolePostureReport("unsupported", provider.ToString(), true, true, false),
        };

    private static async Task<RlsRolePostureReport> ProbePostgresAsync(
        DbConnection connection,
        DatabaseProvider provider,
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
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return new RlsRolePostureReport("unknown", provider.ToString(), true, true, false);
        }

        var roleName = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
        var isSuper = !reader.IsDBNull(1) && reader.GetBoolean(1);
        var bypass = !reader.IsDBNull(2) && reader.GetBoolean(2);
        return new RlsRolePostureReport(
            RoleName: roleName,
            Provider: provider.ToString(),
            IsSuperuser: isSuper,
            CanBypassRls: bypass,
            IsRestricted: !isSuper && !bypass
        );
    }

    private static async Task<RlsRolePostureReport> ProbeSqlServerAsync(
        DbConnection connection,
        DatabaseProvider provider,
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
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return new RlsRolePostureReport("unknown", provider.ToString(), true, true, false);
        }

        var roleName = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
        var isSysAdmin =
            !reader.IsDBNull(1)
            && Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture) == 1;
        var isDbOwner =
            !reader.IsDBNull(2)
            && Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture) == 1;
        var canAlterPolicy =
            !reader.IsDBNull(3)
            && Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture) == 1;
        var canBypass = isSysAdmin || isDbOwner || canAlterPolicy;

        return new RlsRolePostureReport(
            RoleName: roleName,
            Provider: provider.ToString(),
            IsSuperuser: isSysAdmin,
            CanBypassRls: canBypass,
            IsRestricted: !canBypass
        );
    }

    private static async Task<RlsRolePostureReport> ProbeOracleAsync(
        DbConnection connection,
        DatabaseProvider provider,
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
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            return new RlsRolePostureReport("unknown", provider.ToString(), true, true, false);
        }

        var roleName = reader.IsDBNull(0) ? "unknown" : reader.GetString(0);
        var hasExempt =
            !reader.IsDBNull(1)
            && Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture) == 1;

        return new RlsRolePostureReport(
            RoleName: roleName,
            Provider: provider.ToString(),
            IsSuperuser: hasExempt,
            CanBypassRls: hasExempt,
            IsRestricted: !hasExempt
        );
    }
}
