using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Oracle.EntityFrameworkCore.Infrastructure;

namespace Core.Infrastructure.Database;

/// <summary>
/// Extension methods for configuring database in a provider-agnostic way.
/// Just set connection string and provider - everything else is automatic.
/// </summary>
public static class DatabaseExtensions
{
    /// <summary>
    /// Add a DbContext with automatic provider detection and configuration.
    /// Works with SQL Server, Oracle, and PostgreSQL.
    /// </summary>
    public static IServiceCollection AddDatabase<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string? migrationAssembly = null
    )
        where TContext : DbContext
    {
        var options = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(options);

        // Fallback to ConnectionStrings:DefaultConnection if Database section not found
        if (string.IsNullOrEmpty(options.ConnectionString))
        {
            options.ConnectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        var provider = options.GetProvider();

        services.AddDbContext<TContext>(dbOptions =>
        {
            ConfigureProvider(
                dbOptions,
                options,
                provider,
                migrationAssembly ?? typeof(TContext).Assembly.FullName
            );
        });

        // Store options for use in DbContext
        services.AddSingleton(options);

        // Register DbContext alias for repositories/UoW that depend on base DbContext
        services.AddScoped<DbContext>(sp => sp.GetRequiredService<TContext>());

        return services;
    }

    /// <summary>
    /// Configure the appropriate database provider
    /// </summary>
    private static void ConfigureProvider(
        DbContextOptionsBuilder options,
        DatabaseOptions dbOptions,
        DatabaseProvider provider,
        string? migrationAssembly
    )
    {
        switch (provider)
        {
            case DatabaseProvider.SqlServer:
                ConfigureSqlServer(options, dbOptions, migrationAssembly);
                break;

            case DatabaseProvider.Oracle:
                ConfigureOracle(options, dbOptions, migrationAssembly);
                break;

            case DatabaseProvider.PostgreSql:
                ConfigurePostgreSql(options, dbOptions, migrationAssembly);
                break;

            default:
                throw new NotSupportedException($"Database provider '{provider}' is not supported");
        }

        // Common configuration
        if (dbOptions.CommandTimeout > 0)
        {
            options.EnableDetailedErrors();
        }

#if DEBUG
        options.EnableSensitiveDataLogging();
#endif
    }

    private static void ConfigureSqlServer(
        DbContextOptionsBuilder options,
        DatabaseOptions dbOptions,
        string? migrationAssembly
    )
    {
        options.UseSqlServer(
            dbOptions.ConnectionString,
            sqlOptions =>
            {
                if (!string.IsNullOrEmpty(migrationAssembly))
                {
                    sqlOptions.MigrationsAssembly(migrationAssembly);
                }

                if (dbOptions.EnableRetryOnFailure)
                {
                    sqlOptions.EnableRetryOnFailure(dbOptions.MaxRetryCount);
                }

                sqlOptions.CommandTimeout(dbOptions.CommandTimeout);
            }
        );
    }

    private static void ConfigureOracle(
        DbContextOptionsBuilder options,
        DatabaseOptions dbOptions,
        string? migrationAssembly
    )
    {
        // Oracle.EntityFrameworkCore package required
        options.UseOracle(
            dbOptions.ConnectionString,
            oracleOptions =>
            {
                if (!string.IsNullOrEmpty(migrationAssembly))
                {
                    oracleOptions.MigrationsAssembly(migrationAssembly);
                }

                oracleOptions.CommandTimeout(dbOptions.CommandTimeout);

                // CRITICAL: Oracle EF Core v23+ defaults to Oracle 23ai SQL syntax (native BOOLEAN)
                // For Oracle pre-23ai databases (19c, XE, etc.), we MUST set SQL compatibility mode
                // This tells the provider to generate 0/1 instead of TRUE/FALSE literals
                // Without this, you get: ORA-00904: "FALSE": invalid identifier
                oracleOptions.UseOracleSQLCompatibility(OracleSQLCompatibility.DatabaseVersion19);
            }
        );
    }

    private static void ConfigurePostgreSql(
        DbContextOptionsBuilder options,
        DatabaseOptions dbOptions,
        string? migrationAssembly
    )
    {
        // Npgsql.EntityFrameworkCore.PostgreSQL package required
        options.UseNpgsql(
            dbOptions.ConnectionString,
            npgsqlOptions =>
            {
                if (!string.IsNullOrEmpty(migrationAssembly))
                {
                    npgsqlOptions.MigrationsAssembly(migrationAssembly);
                }

                if (dbOptions.EnableRetryOnFailure)
                {
                    npgsqlOptions.EnableRetryOnFailure(dbOptions.MaxRetryCount);
                }

                npgsqlOptions.CommandTimeout(dbOptions.CommandTimeout);
            }
        );
    }
}
