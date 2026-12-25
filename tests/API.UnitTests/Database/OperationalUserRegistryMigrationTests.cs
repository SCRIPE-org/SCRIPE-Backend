using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace API.UnitTests.Database;

public sealed class OperationalUserRegistryMigrationTests
{
    [Theory]
    [InlineData(typeof(global::Media.Infrastructure.Migrations.PostgreSql.PreserveOperationalUserMediaKeys), 1)]
    [InlineData(typeof(global::Finance.Infrastructure.Migrations.PostgreSql.PreserveOperationalUserFinanceKeys), 3)]
    [InlineData(typeof(global::CustomFields.Infrastructure.Migrations.PostgreSql.PreserveOperationalUserCustomFieldsKeys), 6)]
    [InlineData(typeof(global::Media.Infrastructure.Migrations.SqlServer.PreserveOperationalUserMediaKeys), 1)]
    [InlineData(typeof(global::Finance.Infrastructure.Migrations.SqlServer.PreserveOperationalUserFinanceKeys), 3)]
    [InlineData(typeof(global::CustomFields.Infrastructure.Migrations.SqlServer.PreserveOperationalUserCustomFieldsKeys), 6)]
    [InlineData(typeof(global::Media.Infrastructure.Migrations.Oracle.PreserveOperationalUserMediaKeys), 1)]
    [InlineData(typeof(global::Finance.Infrastructure.Migrations.Oracle.PreserveOperationalUserFinanceKeys), 3)]
    [InlineData(typeof(global::CustomFields.Infrastructure.Migrations.Oracle.PreserveOperationalUserCustomFieldsKeys), 6)]
    public void RegistryChangesReserveTargetsBeforeWritingAndReverseExactly(Type type, int writes)
    {
        var (provider, visibility, failure) = type.Namespace!.Split('.').Last() switch
        {
            "Oracle" => ("Oracle.EntityFrameworkCore", "ALL_POLICIES", "RAISE_APPLICATION_ERROR"),
            "SqlServer" => ("Microsoft.EntityFrameworkCore.SqlServer", "security_predicates", "THROW"),
            "PostgreSql" => ("Npgsql.EntityFrameworkCore.PostgreSQL", "row_security_active", "RAISE EXCEPTION"),
            _ => throw new InvalidOperationException(),
        };
        var unsupported = Assert.IsAssignableFrom<Migration>(Activator.CreateInstance(type));
        unsupported.ActiveProvider = "unsupported";
        Assert.Throws<NotSupportedException>(() => unsupported.UpOperations);
        Assert.Throws<NotSupportedException>(() => unsupported.DownOperations);
        var migration = Assert.IsAssignableFrom<Migration>(Activator.CreateInstance(type));
        migration.ActiveProvider = provider;
        var up = Read(migration.UpOperations);
        var down = Read(migration.DownOperations);
        foreach (var sql in new[] { up, down })
        {
            var first = sql.IndexOf("UPDATE ", StringComparison.Ordinal);
            Assert.True(first > 0);
            Assert.Contains(visibility, sql[..first], StringComparison.OrdinalIgnoreCase);
            Assert.Contains(failure, sql[..first], StringComparison.OrdinalIgnoreCase);
            if (provider == "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                Assert.Contains(@"E' \t\r\n\f' || chr(11)", sql[..first]);
                Assert.DoesNotContain(@"E' \t\r\n'", sql[..first]);
            }
            Assert.Contains("'identity.user'", sql[..first]);
            Assert.Contains("'identity.admin'", sql[..first]);
            Assert.DoesNotContain("identity.customer-account", sql);
            Assert.DoesNotContain("DELETE FROM", sql, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("INSERT INTO", sql, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(writes, sql.Split("UPDATE ").Length - 1);
        }

        var expected = Swap(up, "'identity.admin'", "'identity.user'");
        if (writes == 6)
        {
            Assert.Contains("'admins'", up);
            Assert.Contains("'users'", up);
            expected = Swap(expected, "'admins'", "'users'");
        }
        Assert.Equal(expected, down);
    }

    private static string Swap(string value, string left, string right) =>
        value.Replace(left, "__SOURCE_KEY__").Replace(right, left).Replace("__SOURCE_KEY__", right);

    private static string Read(IReadOnlyList<MigrationOperation> operations)
    {
        var sql = Assert.IsType<SqlOperation>(Assert.Single(operations));
        Assert.False(sql.SuppressTransaction);
        return sql.Sql;
    }
}
