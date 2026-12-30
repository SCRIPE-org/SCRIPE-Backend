using Core.Domain.Enums;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity;
using Core.Infrastructure.RowLevelSecurity.Provisioning;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Live PostgreSQL regression test proving <c>PostgresRlsDevRoleBuilder.BuildDevRoleSetupSql</c>
/// handles column-owned <c>SERIAL</c> (<c>deptype = 'a'</c>) and <c>IDENTITY</c> (<c>deptype = 'i'</c>)
/// sequences alongside standalone sequences without raising <c>0A000</c>.
/// </summary>
[Trait("Category", "RlsVerification")]
public sealed class PostgresRlsDevRoleSequenceOwnershipTests
{
    public const string SuperuserConnectionVariable = "SCRIPE_RLS_SUPERUSER_POSTGRESQL_TEST";

    [Fact]
    public async Task BuildDevRoleSetupSql_TransfersTablesAndStandaloneSequences_Without0A000OnOwnedSequences()
    {
        var superConnStr = Environment.GetEnvironmentVariable(SuperuserConnectionVariable);
        if (string.IsNullOrWhiteSpace(superConnStr))
        {
            // Environment-gated live PostgreSQL test; set SCRIPE_RLS_SUPERUSER_POSTGRESQL_TEST to a loopback scratch DB.
            return;
        }

        var csb = new NpgsqlConnectionStringBuilder(superConnStr);
        var host = csb.Host ?? string.Empty;
        if (
            host is not ("localhost" or "127.0.0.1" or "::1")
            || string.IsNullOrWhiteSpace(csb.Database)
            || csb.Database.Equals("postgres", StringComparison.OrdinalIgnoreCase)
        )
        {
            throw new InvalidOperationException(
                $"{SuperuserConnectionVariable} must point to a non-default loopback scratch PostgreSQL database."
            );
        }

        var suffix = Guid.NewGuid().ToString("N")[..10];
        var migratorRole = $"scripe_seqtest_mig_{suffix}";
        var appRole = $"scripe_seqtest_app_{suffix}";
        var serialTable = $"_rls_seqtest_serial_{suffix}";
        var serialSeq = $"{serialTable}_id_seq";
        var identityTable = $"_rls_seqtest_ident_{suffix}";
        var identitySeq = $"{identityTable}_id_seq";
        var standaloneSeq = $"_rls_seqtest_standalone_{suffix}";

        var provisioner = new RlsPolicyProvisioner(
            new RlsPolicyRegistry(),
            new RlsDbContextRegistry([]),
            Options.Create(new DatabaseOptions { Provider = DatabaseProvider.PostgreSql.ToString() }),
            NullLogger<RlsPolicyProvisioner>.Instance
        );

        await using var conn = new NpgsqlConnection(superConnStr);
        await conn.OpenAsync();

        try
        {
            await ExecAsync(
                conn,
                $"""
                CREATE SCHEMA IF NOT EXISTS hrms;
                CREATE TABLE hrms."{serialTable}" (id SERIAL PRIMARY KEY, payload text);
                CREATE TABLE hrms."{identityTable}" (id INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY, payload text);
                CREATE SEQUENCE hrms."{standaloneSeq}";
                """
            );

            var statements = provisioner.BuildDevRoleSetupSql(
                DatabaseProvider.PostgreSql,
                appRoleName: appRole,
                migratorRoleName: migratorRole,
                appRolePassword: $"App_{suffix}_Test!",
                migratorRolePassword: $"Mig_{suffix}_Test!"
            );

            foreach (var stmt in statements)
            {
                await ExecAsync(conn, stmt.Sql);
            }

            // Confirm all three sequences are owned by the migrator role and have expected pg_depend deptype.
            foreach (
                var (seqName, expectedDepType) in new[]
                {
                    (serialSeq, "a"),
                    (identitySeq, "i"),
                    (standaloneSeq, null),
                }
            )
            {
                await using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = """
                    SELECT
                        r.rolname,
                        d.deptype::text,
                        has_sequence_privilege(@app, format('hrms.%I', @seq), 'USAGE'),
                        has_sequence_privilege(@app, format('hrms.%I', @seq), 'SELECT')
                    FROM pg_catalog.pg_class c
                    INNER JOIN pg_catalog.pg_namespace n ON n.oid = c.relnamespace
                    INNER JOIN pg_catalog.pg_roles r ON r.oid = c.relowner
                    LEFT JOIN pg_catalog.pg_depend d
                        ON d.classid = 'pg_catalog.pg_class'::regclass
                       AND d.refclassid = 'pg_catalog.pg_class'::regclass
                       AND d.objid = c.oid
                       AND d.deptype IN ('a', 'i')
                    WHERE n.nspname = 'hrms'
                      AND c.relkind = 'S'
                      AND c.relname = @seq;
                    """;
                checkCmd.Parameters.AddWithValue("app", appRole);
                checkCmd.Parameters.AddWithValue("seq", seqName);

                await using var reader = await checkCmd.ExecuteReaderAsync();
                Assert.True(await reader.ReadAsync(), $"Expected sequence hrms.{seqName} to exist.");
                Assert.Equal(migratorRole, reader.GetString(0));
                Assert.Equal(expectedDepType, reader.IsDBNull(1) ? null : reader.GetString(1));
                Assert.True(reader.GetBoolean(2), $"Expected USAGE privilege on hrms.{seqName}.");
                Assert.True(reader.GetBoolean(3), $"Expected SELECT privilege on hrms.{seqName}.");
            }

            // Confirm least-privilege posture on runtime role.
            await using var roleCmd = conn.CreateCommand();
            roleCmd.CommandText = """
                SELECT rolsuper, rolbypassrls
                FROM pg_catalog.pg_roles
                WHERE rolname = @app;
                """;
            roleCmd.Parameters.AddWithValue("app", appRole);

            await using var roleReader = await roleCmd.ExecuteReaderAsync();
            Assert.True(await roleReader.ReadAsync());
            Assert.False(roleReader.GetBoolean(0));
            Assert.False(roleReader.GetBoolean(1));
        }
        finally
        {
            await ExecAsync(
                conn,
                $"""
                DROP TABLE IF EXISTS hrms."{serialTable}";
                DROP TABLE IF EXISTS hrms."{identityTable}";
                DROP SEQUENCE IF EXISTS hrms."{standaloneSeq}";
                DO $cleanup$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = '{appRole}') THEN
                        EXECUTE pg_catalog.format('DROP OWNED BY %I', '{appRole}');
                        EXECUTE pg_catalog.format('DROP ROLE %I', '{appRole}');
                    END IF;
                    IF EXISTS (SELECT 1 FROM pg_catalog.pg_roles WHERE rolname = '{migratorRole}') THEN
                        EXECUTE pg_catalog.format('REASSIGN OWNED BY %I TO CURRENT_USER', '{migratorRole}');
                        EXECUTE pg_catalog.format('DROP OWNED BY %I', '{migratorRole}');
                        EXECUTE pg_catalog.format('DROP ROLE %I', '{migratorRole}');
                    END IF;
                END
                $cleanup$;
                """
            );
        }
    }

    private static async Task ExecAsync(NpgsqlConnection conn, string sql)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync();
    }
}
