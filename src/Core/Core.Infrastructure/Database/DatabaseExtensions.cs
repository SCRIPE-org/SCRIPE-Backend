using Core.Infrastructure.Persistence;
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

        // P1.7: DbContext pooling — reuses instances instead of allocating new ones per request.
        // EF Core 7+ supports the (sp, options) overload with pooling for interceptor injection.
        services.AddDbContextPool<TContext>(
            (sp, dbOptions) =>
            {
                ConfigureProvider(
                    dbOptions,
                    options,
                    provider,
                    migrationAssembly ?? typeof(TContext).Assembly.GetName().Name
                );

                // Wire AuditableEntityInterceptor so ALL entity changes are tracked
                // and written to the centralized AuditLogs table (in Identity DB)
                // Uses GetService (not GetRequiredService) to allow design-time migration tools
                // to work — they resolve from root provider which cannot resolve scoped services
                var interceptor = sp.GetService<AuditableEntityInterceptor>();
                if (interceptor is not null)
                    dbOptions.AddInterceptors(interceptor);
            },
            poolSize: 128
        );

        // Store options for use in DbContext
        services.AddSingleton(options);

        // Register DbContext alias for repositories/UoW that depend on base DbContext
        services.AddScoped<DbContext>(sp => sp.GetRequiredService<TContext>());

        return services;
    }

    /// <summary>
    /// Add a module-specific DbContext with optional per-module connection string/schema override.
    /// If no module-specific config exists in Database:Modules:{moduleName}, falls back to shared config.
    /// </summary>
    public static IServiceCollection AddModuleDatabase<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string moduleName,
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

        // Resolve module-specific connection string and schema
        var connectionString = options.GetConnectionString(moduleName);
        var schema = options.GetSchema(moduleName);
        var provider = options.GetProvider();

        // Check if module has its own provider override
        if (
            options.Modules.TryGetValue(moduleName, out var moduleOpts)
            && !string.IsNullOrEmpty(moduleOpts.Provider)
            && Enum.TryParse<DatabaseProvider>(moduleOpts.Provider, true, out var moduleProvider)
        )
        {
            provider = moduleProvider;
        }

        // Create module-specific options with resolved values
        var resolvedOptions = new DatabaseOptions
        {
            Provider = provider.ToString(),
            ConnectionString = connectionString,
            Schema = schema,
            EnableRetryOnFailure = options.EnableRetryOnFailure,
            MaxRetryCount = options.MaxRetryCount,
            CommandTimeout = options.CommandTimeout,
        };

        // Register the module-specific DatabaseOptions so BaseDbContext gets the correct
        // schema/provider when THIS context is being resolved
        // P1.7: DbContext pooling for module databases too
        services.AddDbContextPool<TContext>(
            (sp, dbOptions) =>
            {
                ConfigureProvider(
                    dbOptions,
                    resolvedOptions,
                    provider,
                    migrationAssembly ?? typeof(TContext).Assembly.GetName().Name
                );

                // Wire AuditableEntityInterceptor so ALL entity changes are tracked
                // and written to the centralized AuditLogs table (in Identity DB)
                // Uses GetService (not GetRequiredService) to allow design-time migration tools
                var interceptor = sp.GetService<AuditableEntityInterceptor>();
                if (interceptor is not null)
                    dbOptions.AddInterceptors(interceptor);
            },
            poolSize: 128
        );

        // Register resolved options keyed by module name
        services.AddKeyedSingleton(moduleName, resolvedOptions);

        // Register DbContext alias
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
