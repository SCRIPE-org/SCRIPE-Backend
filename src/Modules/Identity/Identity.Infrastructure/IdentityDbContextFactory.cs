using Core.Infrastructure.Database;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Identity.Infrastructure;

/// <summary>
/// Design-time factory for IdentityDbContext.
/// Used exclusively by EF Core tools (add-migration, update-database, etc.)
/// to create a DbContext without the full DI container, avoiding the
/// "Cannot resolve scoped service from root provider" error.
///
/// This is Microsoft's officially recommended pattern:
/// https://learn.microsoft.com/en-us/ef/core/cli/dbcontext-creation#from-a-design-time-factory
/// </summary>
public class IdentityDbContextFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args)
    {
        // Build configuration from appsettings.json (same as runtime)
        var configuration = new ConfigurationBuilder()
            .SetBasePath(FindHostDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();

        // Read database options from config
        var databaseOptions = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(databaseOptions);

        if (string.IsNullOrEmpty(databaseOptions.ConnectionString))
        {
            databaseOptions.ConnectionString =
                configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        // Build DbContextOptions with the correct provider
        var optionsBuilder = new DbContextOptionsBuilder<IdentityDbContext>();
        var provider = databaseOptions.GetProvider();

        switch (provider)
        {
            case DatabaseProvider.Oracle:
                optionsBuilder.UseOracle(
                    databaseOptions.ConnectionString,
                    o =>
                    {
                        o.MigrationsAssembly(typeof(IdentityDbContext).Assembly.GetName().Name);
                        o.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19);
                    }
                );
                break;

            case DatabaseProvider.SqlServer:
                optionsBuilder.UseSqlServer(
                    databaseOptions.ConnectionString,
                    o => o.MigrationsAssembly(typeof(IdentityDbContext).Assembly.GetName().Name)
                );
                break;

            case DatabaseProvider.PostgreSql:
                optionsBuilder.UseNpgsql(
                    databaseOptions.ConnectionString,
                    o => o.MigrationsAssembly(typeof(IdentityDbContext).Assembly.GetName().Name)
                );
                break;

            default:
                throw new NotSupportedException($"Provider '{provider}' is not supported");
        }

        // Create DbContext WITHOUT scoped services (ICurrentUser = null, no interceptors)
        // This is fine because migrations don't need auditing or user tracking
        return new IdentityDbContext(optionsBuilder.Options, databaseOptions);
    }

    /// <summary>
    /// Walk up from the current directory to find the API host directory
    /// containing appsettings.json.
    /// </summary>
    private static string FindHostDirectory()
    {
        // When running from Package Manager Console, the working directory
        // is typically the solution root or the project directory.
        // We need to find src/Host/API/appsettings.json

        var current = Directory.GetCurrentDirectory();

        // Check if appsettings.json is directly here
        if (File.Exists(Path.Combine(current, "appsettings.json")))
            return current;

        // Try common relative paths from solution root
        var candidates = new[]
        {
            Path.Combine(current, "src", "Host", "API"),
            Path.Combine(current, "..", "Host", "API"),
            Path.Combine(current, "..", "..", "Host", "API"),
            Path.Combine(current, "..", "..", "..", "Host", "API"),
        };

        foreach (var candidate in candidates)
        {
            var fullPath = Path.GetFullPath(candidate);
            if (File.Exists(Path.Combine(fullPath, "appsettings.json")))
                return fullPath;
        }

        // Fallback to current directory
        return current;
    }
}
