using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace API.UnitTests.Database;

public sealed class OperationalUserEntitlementMigrationTests
{
    [Theory]
    [InlineData(
        typeof(Entitlements.Infrastructure.Migrations.PostgreSql.PreserveOperationalUserEntitlements),
        "Npgsql.EntityFrameworkCore.PostgreSQL",
        "row_security_active"
    )]
    [InlineData(
        typeof(Entitlements.Infrastructure.Migrations.SqlServer.PreserveOperationalUserEntitlements),
        "Microsoft.EntityFrameworkCore.SqlServer",
        "security_predicates"
    )]
    [InlineData(
        typeof(Entitlements.Infrastructure.Migrations.Oracle.PreserveOperationalUserEntitlements),
        "Oracle.EntityFrameworkCore",
        "ALL_POLICIES"
    )]
    public void RenamesOnlyOperationalFeaturesAndQuotas(Type type, string provider, string visibility)
    {
        var unsupported = Assert.IsAssignableFrom<Migration>(Activator.CreateInstance(type));
        unsupported.ActiveProvider = "unsupported";
        Assert.Throws<NotSupportedException>(() => unsupported.UpOperations);
        Assert.Throws<NotSupportedException>(() => unsupported.DownOperations);

        var migration = Assert.IsAssignableFrom<Migration>(Activator.CreateInstance(type));
        migration.ActiveProvider = provider;
        Check(migration.UpOperations, "Identity.Admins", "Identity.Users", "admin", "user");
        Check(migration.DownOperations, "Identity.Users", "Identity.Admins", "user", "admin");

        void Check(
            IReadOnlyList<MigrationOperation> operations,
            string source,
            string target,
            string oldQuota,
            string newQuota
        )
        {
            var operation = Assert.IsType<SqlOperation>(Assert.Single(operations));
            Assert.False(operation.SuppressTransaction);
            var sql = operation.Sql;
            int write = sql.IndexOf("UPDATE ", StringComparison.Ordinal);
            Assert.True(write > 0);
            var guards = sql[..write];
            Assert.Contains(visibility, guards, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Ambiguous quota counter or lease ownership", guards);
            Assert.Contains("COUNT(DISTINCT", guards, StringComparison.OrdinalIgnoreCase);
            Assert.Contains($"'{oldQuota}'", guards);
            Assert.Contains($"'{newQuota}'", guards);
            Assert.DoesNotContain("customer_account", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Identity.CustomerAccounts", sql);
            Assert.DoesNotContain("Identity.TotalAdminPool", sql);
            Assert.DoesNotContain("Unlock.Enabled", sql);
            Assert.DoesNotContain("DELETE FROM", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("INSERT INTO", sql, StringComparison.OrdinalIgnoreCase);

            var updates = sql[write..].Split("UPDATE ", StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(6, updates.Length);
            string[] suffixes = ["Enabled", "MaxPerTenant", "Transfer.Enabled", "ResetPassword.Enabled"];
            foreach (var suffix in suffixes)
            {
                Assert.Contains($"{target}.{suffix}", guards);
                var statement = Assert.Single(updates, text => text.Contains($"'{target}.{suffix}'", StringComparison.Ordinal));
                Assert.Contains($"'{source}.{suffix}'", statement);
            }
            foreach (var statement in updates.TakeLast(2))
            {
                Assert.Contains($"'{oldQuota}'", statement);
                Assert.Contains($"'{newQuota}'", statement);
            }
        }
    }
}
