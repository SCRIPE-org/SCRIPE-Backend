using Entitlements.Infrastructure.Migrations.PostgreSql;
using Integrations.Infrastructure.Migrations.PostgreSql;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;

namespace API.IntegrationTests.RowLevelSecurity;

/// <summary>
/// Runs the EF data commands against isolated, transaction-scoped tables. Only the
/// schema qualifier changes so the suite's migrated tenant data stays untouched.
/// </summary>
[Collection(RlsPostgreSqlCollection.Name)]
[Trait("Category", "RlsVerification")]
public sealed class CustomerAccountKeyTransitionTests(RlsPostgreSqlFixture fixture)
{
    private const string Setup = """
        CREATE SCHEMA customer_transition;
        CREATE TABLE customer_transition.features (name text, module text);
        CREATE TABLE customer_transition.quota_counters (
            tenant_id int, resource_type text, used_count int, UNIQUE(tenant_id, resource_type));
        CREATE TABLE customer_transition.quota_reservation_leases (
            id int PRIMARY KEY, tenant_id int, resource_type text, status text);
        CREATE TABLE customer_transition.webhook_subscriptions (id int PRIMARY KEY, events varchar(4000));
        """;

    private static string Command(Migration migration, bool reverse = false)
    {
        migration.ActiveProvider = "Npgsql.EntityFrameworkCore.PostgreSQL";
        var sql = Assert
            .IsType<SqlOperation>(
                Assert.Single(reverse ? migration.DownOperations : migration.UpOperations)
            )
            .Sql;
        return sql.Replace("entitlements.", "customer_transition.", StringComparison.Ordinal)
            .Replace("integrations.", "customer_transition.", StringComparison.Ordinal);
    }

    [RlsPostgreSqlFact]
    public async Task Quotas_PreserveCanonicalTenantsAndMoveLegacyCountersWithTheirLeases()
    {
        await using var connection = await fixture.OpenMigratorConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            Setup
            + """
                INSERT INTO customer_transition.quota_counters VALUES (1,'customer_account',7),(2,'user',11);
                INSERT INTO customer_transition.quota_reservation_leases VALUES
                    (10,1,'customer_account','open'),(11,1,'customer_account','closed'),(12,2,'user','open');
                """;
        await command.ExecuteNonQueryAsync();
        var migration = new PreserveCustomerAccountEntitlementsKeys();
        foreach (var reverse in new[] { false, true, false })
        {
            command.CommandText = Command(migration, reverse);
            await command.ExecuteNonQueryAsync();
            command.CommandText = """
                SELECT (SELECT array_agg(tenant_id || ':' || used_count ORDER BY tenant_id)
                        FROM customer_transition.quota_counters WHERE resource_type = @family) = ARRAY['1:7','2:11']
                   AND (SELECT array_agg(id || ':' || tenant_id || ':' || status ORDER BY id)
                        FROM customer_transition.quota_reservation_leases WHERE resource_type = @family)
                       = ARRAY['10:1:open','11:1:closed','12:2:open'];
                """;
            command.Parameters.AddWithValue("family", reverse ? "user" : "customer_account");
            Assert.True(Assert.IsType<bool>(await command.ExecuteScalarAsync()));
            command.Parameters.Clear();
        }
        await transaction.RollbackAsync();
    }

    [RlsPostgreSqlFact]
    public async Task Webhooks_PreserveCanonicalBytesAndOnlyMoveSelectedLegacyActions()
    {
        await using var connection = await fixture.OpenMigratorConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        const string canonical = """[ "customer_account.created", "*" ]""";
        command.CommandText =
            Setup
            + """
                INSERT INTO customer_transition.webhook_subscriptions VALUES
                    (1,@canonical),(2,'["customer_account.created","booking.created","user.updated"]');
                """;
        command.Parameters.AddWithValue("canonical", canonical);
        await command.ExecuteNonQueryAsync();
        command.Parameters.Clear();
        var migration = new PreserveCustomerAccountIntegrationsKeys();
        foreach (var stage in new[] { "upgrade", "rollback", "reapply" })
        {
            var reverse = stage == "rollback";
            command.CommandText = Command(migration, reverse);
            await command.ExecuteNonQueryAsync();
            if (stage == "upgrade")
            {
                command.CommandText =
                    "SELECT events FROM customer_transition.webhook_subscriptions WHERE id = 1";
                Assert.Equal(canonical, await command.ExecuteScalarAsync());
            }
            command.CommandText =
                "SELECT events FROM customer_transition.webhook_subscriptions WHERE id = 2";
            var family = reverse ? "user" : "customer_account";
            Assert.Equal(
                $"[\"{family}.created\",\"booking.created\",\"{family}.updated\"]",
                await command.ExecuteScalarAsync()
            );
        }
        await transaction.RollbackAsync();
    }

    [RlsPostgreSqlFact]
    public async Task Guards_RejectAmbiguousOwnershipAndDuplicateOrMalformedSelectors()
    {
        await using var connection = await fixture.OpenMigratorConnectionAsync();
        foreach (var (migration, reverse, insert) in InvalidCases())
        {
            await using var transaction = await connection.BeginTransactionAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = Setup + insert;
            await command.ExecuteNonQueryAsync();
            command.CommandText = Command(migration, reverse);
            var error = await Assert.ThrowsAsync<PostgresException>(() =>
                command.ExecuteNonQueryAsync()
            );
            Assert.Equal(PostgresErrorCodes.RaiseException, error.SqlState);
            await transaction.RollbackAsync();
        }
    }

    private static IEnumerable<(Migration, bool, string)> InvalidCases()
    {
        const string counters =
            "INSERT INTO customer_transition.quota_counters VALUES (1,'user',3)";
        yield return (
            new PreserveCustomerAccountEntitlementsKeys(),
            false,
            counters + ",(1,'customer_account',4)"
        );
        yield return (
            new PreserveCustomerAccountEntitlementsKeys(),
            false,
            counters
                + "; INSERT INTO customer_transition.quota_reservation_leases VALUES (5,1,'customer_account','open')"
        );
        yield return (new PreserveCustomerAccountEntitlementsKeys(), true, counters);
        yield return (
            new PreserveCustomerAccountEntitlementsKeys(),
            false,
            "INSERT INTO customer_transition.quota_counters VALUES (1,' Customer_Account ',9)"
        );
        yield return (
            new PreserveCustomerAccountEntitlementsKeys(),
            false,
            "INSERT INTO customer_transition.quota_counters VALUES (1,'customer_account' || chr(11),4)"
        );
        yield return (
            new PreserveCustomerAccountEntitlementsKeys(),
            false,
            "INSERT INTO customer_transition.quota_reservation_leases VALUES (5,1,chr(12) || 'user','open')"
        );
        foreach (
            var events in new[]
            {
                """["user.created","customer_account.created"]""",
                """["customer_account.created","customer_account.created"]""",
                """["user.created","user.created"]""",
                """[" Customer_Account.created "]""",
                """[null]""",
            }
        )
        {
            yield return (
                new PreserveCustomerAccountIntegrationsKeys(),
                false,
                $"INSERT INTO customer_transition.webhook_subscriptions VALUES (1,'{events}')"
            );
        }
        yield return (
            new PreserveCustomerAccountIntegrationsKeys(),
            true,
            """INSERT INTO customer_transition.webhook_subscriptions VALUES (1,'["user.created"]')"""
        );
    }
}
