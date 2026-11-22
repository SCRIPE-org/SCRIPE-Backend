using Core.Infrastructure.Database;
using Hrms.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit.Abstractions;

namespace Hrms.Application.Tests.Persistence;

/// <summary>
/// Verifies the HRMS migration chain on a dedicated PostgreSQL scratch database.
/// </summary>
public sealed class HrmsPostgreSqlMigrationAcceptanceTests
{
    public const string ConnectionVariable = "SCRIPE_HRMS_MIGRATION_POSTGRESQL_TEST";
    private const string ApprovedDatabasePrefix = "SCRIPE_HRMS_MIGRATION_TEST_";
    private readonly ITestOutputHelper _output;

    public HrmsPostgreSqlMigrationAcceptanceTests(ITestOutputHelper output) => _output = output;

    [PostgreSqlMigrationScratchFact]
    public async Task Applies_current_migrations_and_creates_module_owned_queue_tables()
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable)!;
        var parsed = new NpgsqlConnectionStringBuilder(connectionString);
        var isLoopback =
            string.Equals(parsed.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || System.Net.IPAddress.TryParse(parsed.Host, out var address)
                && System.Net.IPAddress.IsLoopback(address);

        Assert.True(isLoopback, "The HRMS migration target must be loopback.");
        Assert.StartsWith(ApprovedDatabasePrefix, parsed.Database, StringComparison.Ordinal);

        var databaseOptions = new DatabaseOptions
        {
            Mode = "Multi",
            Provider = "PostgreSql",
            ConnectionString = connectionString,
            EnableRetryOnFailure = false,
        };
        var options = new DbContextOptionsBuilder<PostgreSqlHrmsDbContext>()
            .UseNpgsql(
                connectionString,
                provider =>
                    provider.MigrationsAssembly(
                        typeof(PostgreSqlHrmsDbContext).Assembly.GetName().Name
                    )
            )
            .Options;

        await using var context = new PostgreSqlHrmsDbContext(options, databaseOptions);
        await context.Database.MigrateAsync();

        var appliedMigrations = await context.Database.GetAppliedMigrationsAsync();
        Assert.Contains(
            appliedMigrations,
            migration => migration.EndsWith("_Initial", StringComparison.Ordinal)
        );
        Assert.Equal(0, await context.OutboxMessages.AsNoTracking().CountAsync());
        Assert.Equal(0, await context.InboxMessages.AsNoTracking().CountAsync());

        await context.Database.OpenConnectionAsync();
        try
        {
            _output.WriteLine(
                $"postgresql_server_version={context.Database.GetDbConnection().ServerVersion}"
            );
            _output.WriteLine($"database={parsed.Database}");
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }

    private sealed class PostgreSqlMigrationScratchFactAttribute : FactAttribute
    {
        public PostgreSqlMigrationScratchFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionVariable)))
                Skip =
                    $"Set {ConnectionVariable} to run against a dedicated loopback HRMS migration scratch database.";
        }
    }
}
