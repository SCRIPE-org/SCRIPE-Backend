using CustomFields.Infrastructure.Migrations.PostgreSql;
using Entitlements.Infrastructure.Migrations.PostgreSql;
using Finance.Infrastructure.Migrations.PostgreSql;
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
            Assert.True(sql.LastIndexOf("RAISE EXCEPTION", StringComparison.Ordinal)
                < sql.IndexOf("UPDATE ", StringComparison.Ordinal));
            Assert.Equal(updateCount, sql.Split($"UPDATE {schema}.").Length - 1);
            // Every source variant and every occupied destination must be rejected
            // before the first exact update, including on the reverse path.
            var guards = sql[..sql.IndexOf("UPDATE ", StringComparison.Ordinal)];
            var keyCount = schema == "customfields" ? 10 : updateCount;
            Assert.Equal(keyCount * 2, guards.Split("lower(btrim(").Length - 1);
            Assert.Equal(keyCount, guards.Split(" <> '").Length - 1);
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

        var expected = schema == "entitlements"
            ? Swap(Swap(up, "'user'", "'customer_account'"), "Identity.Users.", "Identity.CustomerAccounts.")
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
        Assert.DoesNotContain("tenant_feature_definitions", sql);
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
