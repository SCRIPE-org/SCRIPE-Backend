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
                VerifySubscriptionGuards(sql, oracle);
            if (type.Name == "PreserveCustomerAccountEntitlementsKeys")
                VerifyQuotaTransition(sql, oracle, reverse: sql == reverse);
            Assert.DoesNotContain("DELETE FROM", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("TRUNCATE TABLE", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DROP TABLE", sql, StringComparison.OrdinalIgnoreCase);
        }
    }

    // These EF operations use line comments only. Reject block comments so a disabled
    // guard cannot pass as executable SQL. No supported literal contains "--".
    private static string ExecutableSql(string sql)
    {
        Assert.DoesNotContain("/*", sql);
        return string.Join(
            " ",
            sql.ReplaceLineEndings("\n")
                .Split('\n')
                .Select(line => line.Split("--", 2, StringSplitOptions.None)[0].Trim())
                .Where(line => line.Length != 0)
        );
    }

    private static void VerifySubscriptionGuards(string sql, bool oracle)
    {
        var executable = ExecutableSql(sql);
        if (oracle)
        {
            Assert.Contains(
                "IF BITAND(v_seen, v_bit) <> 0 THEN RAISE_APPLICATION_ERROR(-20004, 'Duplicate webhook action'); END IF; v_seen := v_seen + v_bit;",
                executable
            );
            Assert.Contains(
                "ELSIF UTL_RAW.CAST_TO_RAW(v_value) <> UTL_RAW.CAST_TO_RAW('customer_account.' || v_action) THEN RAISE_APPLICATION_ERROR(-20004, 'Occupied or noncanonical webhook selector');",
                executable
            );
            Assert.Contains(
                "IF v_changed THEN v_result := TO_NCLOB(v_array.to_clob());",
                executable
            );
            return;
        }

        Assert.Contains("COUNT(k.action_name), COUNT(DISTINCT k.action_name)", executable);
        Assert.Contains(
            "OR (k.action_name IS NOT NULL AND f.is_source = 0 AND f.is_account = 0) THEN 1 ELSE 0 END)",
            executable
        );
        Assert.Contains(
            "IF EXISTS ( SELECT 1 FROM @candidates WHERE invalid <> 0 OR selected_count <> distinct_keys OR (matched > 0 AND (moved IS NULL OR DATALENGTH(moved) > 8000)) ) THROW 51002, 'Occupied, duplicate, malformed or oversized webhook selection', 1;",
            executable
        );
    }

    private static void VerifyQuotaTransition(string sql, bool oracle, bool reverse)
    {
        var executable = ExecutableSql(sql);
        var oldFeature = reverse ? "Identity.CustomerAccounts" : "Identity.Users";
        var newFeature = reverse ? "Identity.Users" : "Identity.CustomerAccounts";
        foreach (var suffix in new[] { "Enabled", "MaxPerTenant", "Unlock.Enabled" })
        {
            var source = $"{oldFeature}.{suffix}";
            var target = $"{newFeature}.{suffix}";
            var expected = oracle
                ? $"UPDATE \"ENTITLEMENTS\".\"FEATURES\" SET \"NAME\" = '{target}' WHERE NLSSORT(\"NAME\", 'NLS_SORT=BINARY') = NLSSORT('{source}', 'NLS_SORT=BINARY');"
                : $"UPDATE [entitlements].[Features] SET [Name] = '{target}' WHERE ([Name] COLLATE Latin1_General_100_BIN2 = N'{source}' AND DATALENGTH([Name]) = DATALENGTH(N'{source}'));";
            Assert.Contains(expected, executable);
        }

        var sourceKey = reverse ? "customer_account" : "user";
        var destination = reverse ? "user" : "customer_account";
        var normalized = oracle
            ? "LOWER(REGEXP_REPLACE(\"RESOURCE_TYPE\", '^[[:space:]]+|[[:space:]]+$', ''))"
            : "LOWER(TRIM(@whitespace FROM [ResourceType]) COLLATE Latin1_General_100_BIN2)";
        string Lower(string key) =>
            oracle ? $"LOWER('{key}')" : $"LOWER(N'{key}' COLLATE Latin1_General_100_BIN2)";
        string Exact(string key) =>
            oracle
                ? $"(NLSSORT(\"RESOURCE_TYPE\", 'NLS_SORT=BINARY') = NLSSORT('{key}', 'NLS_SORT=BINARY'))"
                : $"([ResourceType] COLLATE Latin1_General_100_BIN2 = N'{key}' AND DATALENGTH([ResourceType]) = DATALENGTH(N'{key}'))";
        var predicate =
            $"WHERE ({normalized} = {Lower(destination)} OR ({normalized} = {Lower(sourceKey)} AND NOT {Exact(sourceKey)}))";
        if (!reverse)
            predicate += $" AND NOT {Exact(destination)}";
        foreach (
            var table in new[]
            {
                oracle ? "QUOTA_COUNTERS" : "QuotaCounters",
                "quota_reservation_leases",
            }
        )
        {
            var check = oracle
                ? $"SELECT COUNT(*) INTO conflicts FROM \"ENTITLEMENTS\".\"{table}\" {predicate}; IF conflicts > 0 THEN RAISE_APPLICATION_ERROR(-20002,"
                : $"SELECT 1 FROM [entitlements].[{table}] {predicate} ) THROW 51002,";
            Assert.Contains(check, executable);
        }
        Assert.Contains(
            oracle
                ? "GROUP BY \"TENANT_ID\" HAVING \"TENANT_ID\" IS NULL OR COUNT(DISTINCT \"RESOURCE_TYPE\") > 1 OR SUM(is_counter) > 1"
                : "GROUP BY [TenantId] HAVING [TenantId] IS NULL OR COUNT(DISTINCT [ResourceType]) > 1 OR SUM(is_counter) > 1",
            executable
        );
    }

    private static string Read(IReadOnlyList<MigrationOperation> operations)
    {
        var sql = Assert.IsType<SqlOperation>(Assert.Single(operations));
        Assert.False(sql.SuppressTransaction);
        return sql.Sql;
    }
}
