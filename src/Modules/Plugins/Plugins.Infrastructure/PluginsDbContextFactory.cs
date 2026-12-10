using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Plugins.Infrastructure.Persistence;

namespace Plugins.Infrastructure;

/// <summary>
/// Base design-time factory for creating Plugins DbContext instances during EF Core
/// migration scaffolding. Resolves connection strings from appsettings.json.
/// </summary>
/// <typeparam name="TContext">The provider-specific DbContext type.</typeparam>
/// <summary>
/// Represents the BasePluginsDbContextFactory type.
/// </summary>
public abstract class BasePluginsDbContextFactory<TContext> : IDesignTimeDbContextFactory<TContext>
    where TContext : DbContext
{
    protected abstract string ProviderName { get; }

    public TContext CreateDbContext(string[] args)
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
            ?? "Development";
        var isLocalOrDev =
            !environment.Equals("Production", StringComparison.OrdinalIgnoreCase)
            && !environment.Equals("Staging", StringComparison.OrdinalIgnoreCase);

        var hostDir = FindHostDirectory();
        var builder = new ConfigurationBuilder()
            .SetBasePath(hostDir)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true);

        if (isLocalOrDev)
        {
            builder.AddJsonFile("appsettings.local.json", optional: true);
        }

        if (isLocalOrDev)
        {
            var devEnvFile = $".env.{environment.ToLowerInvariant()}";
            var hasDevEnv = File.Exists(Path.Combine(hostDir, devEnvFile));
            var hasLocalEnv = File.Exists(Path.Combine(hostDir, ".env.local"));

            if (hasDevEnv || hasLocalEnv)
            {
                if (hasDevEnv)
                    builder.LoadDotEnvFile(hostDir, devEnvFile);
                if (hasLocalEnv)
                    builder.LoadDotEnvFile(hostDir, ".env.local");
            }
            else
            {
                builder.LoadDotEnvFile(hostDir, ".env");
            }
        }
        else
        {
            builder
                .LoadDotEnvFile(hostDir, ".env")
                .LoadDotEnvFile(hostDir, $".env.{environment.ToLowerInvariant()}");
        }

        var fileConfiguration = builder.Build();
        var environmentPrefix = fileConfiguration["Branding:EnvironmentPrefix"] ?? "SCRIPE_";
        builder.AddEnvironmentVariables(environmentPrefix);
        builder.AddEnvironmentVariables();

        var configuration = builder.Build();

        var databaseOptions = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(databaseOptions);

        if (string.IsNullOrEmpty(databaseOptions.ConnectionString))
            databaseOptions.ConnectionString = configuration.GetConnectionString(
                "DefaultConnection"
            ) ?? "";

        var connectionString = databaseOptions.GetMigrationConnectionString("Plugins");

        if (string.IsNullOrEmpty(connectionString))
        {
            connectionString = ProviderName switch
            {
                "Oracle" => "Data Source=localhost;User Id=dummy;Password=dummy",
                "PostgreSql" => "Host=localhost;Database=dummy",
                _ => "Server=localhost;Database=dummy",
            };
        }

        var resolvedOptions = new DatabaseOptions
        {
            Provider = ProviderName,
            ConnectionString = connectionString,
            MigrationConnectionString = connectionString,
            Schema = databaseOptions.GetSchema("Plugins"),
            EnableRetryOnFailure = databaseOptions.EnableRetryOnFailure,
            MaxRetryCount = databaseOptions.MaxRetryCount,
            CommandTimeout = databaseOptions.CommandTimeout,
        };

        var optionsBuilder = new DbContextOptionsBuilder<TContext>();
        ConfigureOptions(optionsBuilder, connectionString);

        return (TContext)
            Activator.CreateInstance(
                typeof(TContext),
                optionsBuilder.Options,
                resolvedOptions,
                null
            )!;
    }

    protected abstract void ConfigureOptions(
        DbContextOptionsBuilder optionsBuilder,
        string connectionString
    );

    private static string FindHostDirectory()
    {
        var current = Directory.GetCurrentDirectory();

        if (File.Exists(Path.Combine(current, "appsettings.json")))
            return current;

        var candidates = new[]
        {
            Path.Combine(current, "src", "Host", "API"),
            Path.Combine(current, "SCRIPE-Backend", "src", "Host", "API"),
            Path.Combine(current, "..", "Host", "API"),
            Path.Combine(current, "..", "..", "Host", "API"),
            Path.Combine(current, "..", "..", "..", "Host", "API"),
            Path.Combine(current, "..", "..", "..", "..", "Host", "API"),
        };

        foreach (var candidate in candidates)
        {
            var fullPath = Path.GetFullPath(candidate);
            if (File.Exists(Path.Combine(fullPath, "appsettings.json")))
                return fullPath;
        }

        return current;
    }
}

/// <summary>Design-time factory for SQL Server Plugins migrations.</summary>
/// <summary>
/// Represents the SqlServerPluginsDbContextFactory type.
/// </summary>
public class SqlServerPluginsDbContextFactory
    : BasePluginsDbContextFactory<SqlServerPluginsDbContext>
{
    protected override string ProviderName => DatabaseProvider.SqlServer.ToString();

    protected override void ConfigureOptions(
        DbContextOptionsBuilder optionsBuilder,
        string connectionString
    )
    {
        optionsBuilder.UseSqlServer(connectionString, o =>
            o.MigrationsAssembly(typeof(SqlServerPluginsDbContext).Assembly.GetName().Name)
        );
    }
}

/// <summary>Design-time factory for Oracle Plugins migrations.</summary>
/// <summary>
/// Represents the OraclePluginsDbContextFactory type.
/// </summary>
public class OraclePluginsDbContextFactory : BasePluginsDbContextFactory<OraclePluginsDbContext>
{
    protected override string ProviderName => DatabaseProvider.Oracle.ToString();

    protected override void ConfigureOptions(
        DbContextOptionsBuilder optionsBuilder,
        string connectionString
    )
    {
        optionsBuilder.UseOracle(connectionString, o =>
        {
            o.MigrationsAssembly(typeof(OraclePluginsDbContext).Assembly.GetName().Name);
            o.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19);
        });
    }
}

/// <summary>Design-time factory for PostgreSQL Plugins migrations.</summary>
/// <summary>
/// Represents the PostgreSqlPluginsDbContextFactory type.
/// </summary>
public class PostgreSqlPluginsDbContextFactory
    : BasePluginsDbContextFactory<PostgreSqlPluginsDbContext>
{
    protected override string ProviderName => DatabaseProvider.PostgreSql.ToString();

    protected override void ConfigureOptions(
        DbContextOptionsBuilder optionsBuilder,
        string connectionString
    )
    {
        optionsBuilder.UseNpgsql(connectionString, o =>
            o.MigrationsAssembly(typeof(PostgreSqlPluginsDbContext).Assembly.GetName().Name)
        );
    }
}
