using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure;

/// <summary>
/// Base Design-time factory for Venue Module DbContexts.
/// </summary>
public abstract class BaseVenueDbContextFactory<TContext> : IDesignTimeDbContextFactory<TContext>
    where TContext : DbContext
{
    /// <summary>Gets the target database provider identifier used for migration configuration.</summary>
    protected abstract string ProviderName { get; }

    /// <summary>
    /// Creates a configured design-time <typeparamref name="TContext"/> instance for EF Core CLI tooling.
    /// </summary>
    /// <param name="args">Command-line arguments passed by design-time tooling.</param>
    /// <returns>An initialized <typeparamref name="TContext"/> instance.</returns>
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

        // Keep design-time EF operations consistent with the API host: process
        // environment variables override JSON and dotenv configuration, which
        // allows CLI migration/reset commands to target an explicitly selected database.
        builder.AddEnvironmentVariables();

        var configuration = builder.Build();

        var databaseOptions = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(databaseOptions);

        if (string.IsNullOrEmpty(databaseOptions.ConnectionString))
        {
            databaseOptions.ConnectionString = configuration.GetConnectionString(
                "DefaultConnection"
            ) ?? "";
        }

        var connectionString = databaseOptions.GetMigrationConnectionString("Venue");
        if (string.IsNullOrEmpty(connectionString))
        {
            connectionString = databaseOptions.GetMigrationConnectionString("FacilityOperations");
        }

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
            Schema = databaseOptions.GetSchema("Venue")
                ?? databaseOptions.GetSchema("FacilityOperations"),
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

    /// <summary>
    /// Applies database-provider-specific options to the <see cref="DbContextOptionsBuilder"/>.
    /// </summary>
    /// <param name="optionsBuilder">The EF Core options builder to configure.</param>
    /// <param name="connectionString">Resolved database connection string.</param>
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
