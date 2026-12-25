using Core.Infrastructure.Database;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace API.UnitTests.Database;

/// <summary>Render actual provider SQL without opening a database connection.</summary>
public sealed class CustomerAccountSchemaMigrationTests
{
    private const string Before = "AddAccountPreferencesAndOverviewLayout";
    private const string After = "PreserveCustomerAccountIdentity";

    [Theory]
    [InlineData(Before, After, "Users", "CustomerAccounts")]
    [InlineData(After, Before, "CustomerAccounts", "Users")]
    public void SqlServerKeepsIdentitySchema(string from, string to, string source, string target)
    {
        using var context = new SqlServerIdentityDbContext(
            new DbContextOptionsBuilder<SqlServerIdentityDbContext>().UseSqlServer().Options,
            new DatabaseOptions { Provider = DatabaseProvider.SqlServer.ToString() }
        );
        var sql = context.GetService<IMigrator>().GenerateScript(from, to);

        Assert.Contains($"sp_rename N'[identity].[{source}]', N'{target}', 'OBJECT'", sql);
        Assert.DoesNotContain("ALTER SCHEMA", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(Before, After, "USERS", "CUSTOMER_ACCOUNTS")]
    [InlineData(After, Before, "CUSTOMER_ACCOUNTS", "USERS")]
    public void OracleKeepsIdentitySchema(string from, string to, string source, string target)
    {
        using var context = new OracleIdentityDbContext(
            new DbContextOptionsBuilder<OracleIdentityDbContext>().UseOracle().Options,
            new DatabaseOptions { Provider = DatabaseProvider.Oracle.ToString() }
        );
        var sql = context.GetService<IMigrator>().GenerateScript(from, to);

        Assert.Contains($"ALTER TABLE \"IDENTITY\".\"{source}\" RENAME TO \"{target}\"", sql);
    }
}
