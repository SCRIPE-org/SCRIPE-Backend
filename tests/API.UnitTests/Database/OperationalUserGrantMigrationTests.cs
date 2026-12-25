using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace API.UnitTests.Database;

public sealed class OperationalUserGrantMigrationTests
{
    [Theory]
    [InlineData(
        typeof(Identity.Infrastructure.Migrations.PostgreSql.PreserveOperationalUserGrants),
        "Npgsql.EntityFrameworkCore.PostgreSQL",
        "row_security_active"
    )]
    [InlineData(
        typeof(Identity.Infrastructure.Migrations.Oracle.PreserveOperationalUserGrants),
        "Oracle.EntityFrameworkCore",
        "ALL_POLICIES"
    )]
    [InlineData(
        typeof(Identity.Infrastructure.Migrations.SqlServer.PreserveOperationalUserGrants),
        "Microsoft.EntityFrameworkCore.SqlServer",
        "security_predicates"
    )]
    public void BothDirectionsPreserveGrantIdsAndGuardVisibility(Type type, string provider, string visibility)
    {
        Migration Create(string name)
        {
            var migration = Assert.IsAssignableFrom<Migration>(Activator.CreateInstance(type));
            migration.ActiveProvider = name;
            return migration;
        }

        var unsupported = Create("unsupported");
        Assert.Throws<NotSupportedException>(() => unsupported.UpOperations);
        Assert.Throws<NotSupportedException>(() => unsupported.DownOperations);
        var migration = Create(provider);
        var up = Read(migration.UpOperations);
        var down = Read(migration.DownOperations);
        Assert.NotEqual(up, down);
        foreach (var sql in new[] { up, down })
        {
            var firstWrite = sql.IndexOf("UPDATE ", StringComparison.OrdinalIgnoreCase);
            Assert.True(firstWrite > 0);
            Assert.Contains(visibility, sql[..firstWrite], StringComparison.OrdinalIgnoreCase);
            Assert.Contains("admins.break_glass", sql);
            Assert.Contains("admins.read", sql);
            Assert.Contains("Identity.Admins", sql);
            Assert.Contains("Identity.Users", sql);
            Assert.DoesNotContain("Identity.CustomerAccounts", sql);
            Assert.DoesNotContain("DELETE FROM", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("DROP TABLE", sql, StringComparison.OrdinalIgnoreCase);
            foreach (var action in new[]
            {
                "view", "view_details", "create", "update", "delete", "assign_roles",
                "reset_password", "bulk_activate", "bulk_deactivate", "bulk_delete",
                "impersonate", "transfer", "import", "export",
            })
                Assert.Contains($"'{action}'", sql);

            foreach (var suffix in new[] { "Enabled", "MaxPerTenant", "Transfer.Enabled", "ResetPassword.Enabled" })
                Assert.Contains(suffix, sql);
        }

        if (provider == "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            Assert.Contains("src constant text := 'admins'", up);
            Assert.Contains("src constant text := 'users'", down);
            Assert.Contains("GROUP BY key HAVING count(*) > 1", up);
            Assert.Contains("ORDER BY pos", up);
            Assert.Contains("action = ANY(actions)", up);
            Assert.Contains("permission_code = ANY(source_codes)", up);
            Assert.DoesNotContain("IS NOT JSON OBJECT", up);
        }
    }

    private static string Read(IReadOnlyList<MigrationOperation> operations)
    {
        var operation = Assert.IsType<SqlOperation>(Assert.Single(operations));
        Assert.False(operation.SuppressTransaction);
        return operation.Sql;
    }
}
