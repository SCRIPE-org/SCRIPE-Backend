using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace API.UnitTests.Database;

/// <summary>Inspect both directions of the data-only operations without connecting to either provider.</summary>
public sealed class CustomerAccountProviderDataMigrationTests
{
    [Theory]
    [InlineData(
        typeof(Identity.Infrastructure.Migrations.Oracle.PreserveCustomerAccountGrants),
        "Identity.Users",
        "Identity.CustomerAccounts"
    )]
    [InlineData(
        typeof(Identity.Infrastructure.Migrations.SqlServer.PreserveCustomerAccountGrants),
        "Identity.Users",
        "Identity.CustomerAccounts"
    )]
    [InlineData(
        typeof(Integrations.Infrastructure.Migrations.Oracle.PreserveCustomerAccountIntegrationsKeys),
        "user.",
        "customer_account."
    )]
    [InlineData(
        typeof(Integrations.Infrastructure.Migrations.SqlServer.PreserveCustomerAccountIntegrationsKeys),
        "user.",
        "customer_account."
    )]
    [InlineData(
        typeof(Entitlements.Infrastructure.Migrations.Oracle.PreserveCustomerAccountEntitlementsKeys),
        "Identity.Users",
        "Identity.CustomerAccounts"
    )]
    [InlineData(
        typeof(Entitlements.Infrastructure.Migrations.SqlServer.PreserveCustomerAccountEntitlementsKeys),
        "Identity.Users",
        "Identity.CustomerAccounts"
    )]
    [InlineData(
        typeof(Compliance.Infrastructure.Migrations.Oracle.PreserveCustomerAccountComplianceKeys),
        "User",
        "CustomerAccount"
    )]
    [InlineData(
        typeof(Compliance.Infrastructure.Migrations.SqlServer.PreserveCustomerAccountComplianceKeys),
        "User",
        "CustomerAccount"
    )]
    [InlineData(
        typeof(CustomFields.Infrastructure.Migrations.Oracle.PreserveCustomerAccountCustomFieldsKeys),
        "identity.user",
        "identity.customer-account"
    )]
    [InlineData(
        typeof(CustomFields.Infrastructure.Migrations.SqlServer.PreserveCustomerAccountCustomFieldsKeys),
        "identity.user",
        "identity.customer-account"
    )]
    [InlineData(
        typeof(Media.Infrastructure.Migrations.Oracle.PreserveCustomerAccountMediaKeys),
        "identity.user",
        "identity.customer-account"
    )]
    [InlineData(
        typeof(Media.Infrastructure.Migrations.SqlServer.PreserveCustomerAccountMediaKeys),
        "identity.user",
        "identity.customer-account"
    )]
    [InlineData(
        typeof(global::Finance.Infrastructure.Migrations.Oracle.PreserveCustomerAccountFinanceKeys),
        "identity.user",
        "identity.customer-account"
    )]
    [InlineData(
        typeof(global::Finance.Infrastructure.Migrations.SqlServer.PreserveCustomerAccountFinanceKeys),
        "identity.user",
        "identity.customer-account"
    )]
    public void BothDirectionsGuardAndPreserveRows(Type type, string oldKey, string newKey)
    {
        var oracle = type.Namespace!.EndsWith(".Oracle", StringComparison.Ordinal);
        Migration Create(string provider)
        {
            var migration = Assert.IsAssignableFrom<Migration>(Activator.CreateInstance(type));
            migration.ActiveProvider = provider;
            return migration;
        }

        var wrong = Create("Npgsql.EntityFrameworkCore.PostgreSQL");
        Assert.Throws<NotSupportedException>(() => wrong.UpOperations);
        Assert.Throws<NotSupportedException>(() => wrong.DownOperations);

        var migration = Create(
            oracle ? "Oracle.EntityFrameworkCore" : "Microsoft.EntityFrameworkCore.SqlServer"
        );
        var forward = Read(migration.UpOperations);
        var reverse = Read(migration.DownOperations);
        Assert.NotEqual(forward, reverse);
        foreach (var sql in new[] { forward, reverse })
        {
            Assert.Contains(oldKey, sql);
            Assert.Contains(newKey, sql);
            var write = sql.IndexOf("UPDATE ", StringComparison.OrdinalIgnoreCase);
            Assert.True(write > 0);
            var guards = sql[..write];
            Assert.Contains(
                oracle ? "LOCK TABLE" : "TABLOCKX",
                guards,
                StringComparison.OrdinalIgnoreCase
            );
            Assert.Contains(
                oracle ? "ALL_POLICIES" : "security_predicates",
                guards,
                StringComparison.OrdinalIgnoreCase
            );
            Assert.Contains(
                oracle ? "RAISE_APPLICATION_ERROR" : "THROW",
                guards,
                StringComparison.OrdinalIgnoreCase
            );
            if (!oracle)
                Assert.Contains("@@TRANCOUNT", guards);
            if (type.Name == "PreserveCustomerAccountIntegrationsKeys")
            {
                Assert.Contains(
                    oracle ? "BITAND(v_seen, v_bit)" : "selected_count <> distinct_keys",
                    guards
                );
                Assert.Contains(oracle ? "IF v_changed THEN" : "f.is_account = 0", sql);
                Assert.Contains("customer_account.", guards);
            }
            if (type.Name == "PreserveCustomerAccountEntitlementsKeys")
            {
                Assert.Contains("UNION ALL", guards);
                Assert.Contains("SUM(is_counter) > 1", guards);
                Assert.Contains("COUNT(DISTINCT", guards);
                Assert.Contains(oracle ? "GROUP BY \"TENANT_ID\"" : "GROUP BY [TenantId]", guards);
            }
            Assert.DoesNotContain("DELETE FROM", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("TRUNCATE TABLE", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DROP TABLE", sql, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string Read(IReadOnlyList<MigrationOperation> operations)
    {
        var sql = Assert.IsType<SqlOperation>(Assert.Single(operations));
        Assert.False(sql.SuppressTransaction);
        return sql.Sql;
    }
}
