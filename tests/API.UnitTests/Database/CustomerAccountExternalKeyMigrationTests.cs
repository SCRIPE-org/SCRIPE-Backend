using Compliance.Infrastructure.Migrations.PostgreSql;
using CustomFields.Infrastructure.Migrations.PostgreSql;
using Entitlements.Infrastructure.Migrations.PostgreSql;
using Finance.Infrastructure.Migrations.PostgreSql;
using Integrations.Infrastructure.Migrations.PostgreSql;
using Media.Infrastructure.Migrations.PostgreSql;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace API.UnitTests.Database;

/// <summary>Inspect EF's data-only commands without connecting to a database.</summary>
public sealed class CustomerAccountExternalKeyMigrationTests
{
    [Theory]
    [InlineData(typeof(PreserveCustomerAccountCustomFieldsKeys), "customfields", 6)]
    [InlineData(typeof(PreserveCustomerAccountMediaKeys), "media", 1)]
    [InlineData(typeof(PreserveCustomerAccountFinanceKeys), "finance", 3)]
    [InlineData(typeof(PreserveCustomerAccountEntitlementsKeys), "entitlements", 5)]
    public void BothDirectionsRequirePostgresAndGuardBeforeWriting(
        Type migrationType,
        string schema,
        int updateCount
    )
    {
        var other = Create(migrationType, "Microsoft.EntityFrameworkCore.SqlServer");
        Assert.Throws<NotSupportedException>(() => other.UpOperations);
        Assert.Throws<NotSupportedException>(() => other.DownOperations);

        var migration = Create(migrationType, "Npgsql.EntityFrameworkCore.PostgreSQL");
        var up = Read(migration.UpOperations);
        var down = Read(migration.DownOperations);
        foreach (var sql in new[] { up, down })
        {
            Assert.StartsWith($"LOCK TABLE {schema}.", sql);
            Assert.Contains("row_security_active(", sql);
            Assert.Contains("RAISE EXCEPTION", sql);
            Assert.True(
                sql.LastIndexOf("RAISE EXCEPTION", StringComparison.Ordinal)
                    < sql.IndexOf("UPDATE ", StringComparison.Ordinal)
            );
            Assert.Equal(updateCount, sql.Split($"UPDATE {schema}.").Length - 1);
            // Forward quota guards permit exact customer keys already provisioned
            // for tenants that have no competing legacy ownership.
            var guards = sql[..sql.IndexOf("UPDATE ", StringComparison.Ordinal)];
            var keyCount = schema == "customfields" ? 10 : updateCount;
            Assert.Equal(keyCount * 2, guards.Split("lower(btrim(").Length - 1);
            var exactQuotaChecks = schema == "entitlements" && sql == up ? 2 : 0;
            Assert.Equal(keyCount + exactQuotaChecks, guards.Split(" <> '").Length - 1);
            // Finance accepts a registered source type with no specific record ID.
            if (schema == "finance")
                Assert.DoesNotContain("source_entity_id", sql);
            Assert.DoesNotContain("DELETE ", sql);
            Assert.DoesNotContain("INSERT ", sql);
            Assert.DoesNotContain(" LIKE ", sql);
            Assert.DoesNotContain("json", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("identity.admin", sql);
            Assert.DoesNotContain("identity.user-group", sql);
        }

        var expected =
            schema == "entitlements"
                ? Swap(
                    Swap(
                        up.Replace(
                            " AND resource_type <> 'customer_account'",
                            string.Empty,
                            StringComparison.Ordinal
                        ),
                        "'user'",
                        "'customer_account'"
                    ),
                    "Identity.Users.",
                    "Identity.CustomerAccounts."
                )
                : Swap(up, "'identity.user'", "'identity.customer-account'");
        if (schema == "customfields")
        {
            expected = Swap(expected, "'users'", "'customer-accounts'");
            Assert.Contains("owning_module IS DISTINCT FROM 'Identity'", up);
            Assert.Contains("reference_target_entity_type_key", up);
            Assert.Contains("value_target_entity_type_key", up);
        }
        Assert.Equal(expected, down);
        Assert.NotEqual(up, down);
    }

    [Fact]
    public void MovePlatformFeaturesAndBothQuotaStoresWithoutChangingTenantDefinedFeatures()
    {
        var migration = new PreserveCustomerAccountEntitlementsKeys
        {
            ActiveProvider = "Npgsql.EntityFrameworkCore.PostgreSQL",
        };
        var sql = Read(migration.UpOperations);
        foreach (var suffix in new[] { "Enabled", "MaxPerTenant", "Unlock.Enabled" })
        {
            Assert.Contains(
                $"SET name = 'Identity.CustomerAccounts.{suffix}' WHERE name = 'Identity.Users.{suffix}'",
                sql
            );
        }

        Assert.Contains("UPDATE entitlements.quota_counters", sql);
        Assert.Contains("UPDATE entitlements.quota_reservation_leases", sql);
        Assert.Contains("SET resource_type = 'customer_account'", sql);
        Assert.Contains("GROUP BY tenant_id", sql);
        Assert.Contains("COUNT(DISTINCT resource_type) > 1", sql);
        Assert.Contains("SUM(is_counter) > 1", sql);
        Assert.DoesNotContain("tenant_feature_definitions", sql);
    }

    [Theory]
    [InlineData(false, "user", "customer_account", "User", "CustomerAccount")]
    [InlineData(true, "customer_account", "user", "CustomerAccount", "User")]
    public void CustomerContractsGuardBothDirectionsBeforeChangingStoredValues(
        bool reverse,
        string eventSource,
        string eventTarget,
        string inventorySource,
        string inventoryTarget
    )
    {
        string Commands(Type type)
        {
            var other = Create(type, "Microsoft.EntityFrameworkCore.SqlServer");
            Assert.Throws<NotSupportedException>(() => other.UpOperations);
            Assert.Throws<NotSupportedException>(() => other.DownOperations);
            var migration = Create(type, "Npgsql.EntityFrameworkCore.PostgreSQL");
            var sql = Read(reverse ? migration.DownOperations : migration.UpOperations);
            Assert.StartsWith("LOCK TABLE ", sql);
            Assert.Contains("row_security_active(", sql);
            Assert.Contains("RAISE EXCEPTION", sql);
            Assert.True(
                sql.LastIndexOf("RAISE EXCEPTION", StringComparison.Ordinal)
                    < sql.IndexOf("UPDATE ", StringComparison.Ordinal)
            );
            Assert.DoesNotContain("DELETE FROM", sql);
            return sql;
        }

        var subscriptions = Commands(typeof(PreserveCustomerAccountIntegrationsKeys));
        Assert.Contains($"split_part(event_key, '.', 1) = '{eventSource}'", subscriptions);
        Assert.Contains($"THEN '{eventTarget}.'", subscriptions);
        Assert.Contains("created|updated|deleted|blocked|unblocked|invited", subscriptions);
        Assert.Contains("ELSE event_key END", subscriptions);
        Assert.Contains("ORDER BY ordinal", subscriptions);
        Assert.Contains("selected_count <> distinct_keys", subscriptions);
        Assert.Contains("count(DISTINCT action_name)", subscriptions);
        Assert.Contains("char_length(moved) > 4000", subscriptions);
        Assert.Contains("current_row.id = candidates.id AND candidates.matched > 0", subscriptions);

        var inventory = Commands(typeof(PreserveCustomerAccountComplianceKeys));
        Assert.Contains("GROUP BY tenant_id, field_name HAVING count(*) > 1", inventory);
        Assert.Contains($"SET entity_name = '{inventoryTarget}'", inventory);
        Assert.Contains(
            $"WHERE module_name = 'Identity' AND entity_name = '{inventorySource}'",
            inventory
        );
        Assert.Contains(
            "field_name IN ('Email', 'FullName', 'PasswordHash', 'PhoneNumber')",
            inventory
        );
    }

    private static Migration Create(Type type, string provider)
    {
        var migration = Assert.IsAssignableFrom<Migration>(Activator.CreateInstance(type));
        migration.ActiveProvider = provider;
        return migration;
    }

    private static string Read(IReadOnlyList<MigrationOperation> operations)
    {
        var operation = Assert.IsType<SqlOperation>(Assert.Single(operations));
        Assert.False(operation.SuppressTransaction);
        return operation.Sql;
    }

    private static string Swap(string text, string oldKey, string newKey) =>
        text.Replace(oldKey, "__first__").Replace(newKey, oldKey).Replace("__first__", newKey);
}
