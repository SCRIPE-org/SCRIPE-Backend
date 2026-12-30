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
        using var context = CreateRetainedIdentityContext(DatabaseProvider.SqlServer);
        var sql = context.GetService<IMigrator>().GenerateScript(from, to);

        Assert.Contains($"sp_rename N'[identity].[{source}]', N'{target}', 'OBJECT'", sql);
        Assert.DoesNotContain("ALTER SCHEMA", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(Before, After, "USERS", "CUSTOMER_ACCOUNTS")]
    [InlineData(After, Before, "CUSTOMER_ACCOUNTS", "USERS")]
    public void OracleKeepsIdentitySchema(string from, string to, string source, string target)
    {
        using var context = CreateRetainedIdentityContext(DatabaseProvider.Oracle);
        var sql = context.GetService<IMigrator>().GenerateScript(from, to);

        Assert.Contains($"ALTER TABLE \"IDENTITY\".\"{source}\" RENAME TO \"{target}\"", sql);
    }

    // Only script-generation tests use these historical contexts. Production owns live model checks.
    internal static IdentityDbContext CreateRetainedIdentityContext(DatabaseProvider provider) =>
        provider switch
        {
            DatabaseProvider.SqlServer => new SqlServerIdentityDbContext(
                new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
                    .UseSqlServer(options => options.MigrationsAssembly(typeof(CustomerAccountSchemaMigrationTests).Assembly.GetName().Name!))
                    .Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            DatabaseProvider.Oracle => new OracleIdentityDbContext(
                new DbContextOptionsBuilder<OracleIdentityDbContext>()
                    .UseOracle(options => options.MigrationsAssembly(typeof(CustomerAccountSchemaMigrationTests).Assembly.GetName().Name!))
                    .Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            DatabaseProvider.PostgreSql => new PostgreSqlIdentityDbContext(
                new DbContextOptionsBuilder<PostgreSqlIdentityDbContext>()
                    .UseNpgsql(options => options.MigrationsAssembly(typeof(CustomerAccountSchemaMigrationTests).Assembly.GetName().Name!))
                    .Options,
                new DatabaseOptions { Provider = provider.ToString() }
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(provider)),
        };
}
