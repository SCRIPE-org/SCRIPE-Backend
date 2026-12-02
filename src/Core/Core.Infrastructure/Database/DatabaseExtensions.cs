using Core.Infrastructure.Outbox;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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

        // Register DbContext with scoped lifetime.
        // NOTE: AddDbContext (not Pool) is used because BaseDbContext constructor depends on
        // ICurrentUser (scoped). AddDbContextPool resolves ALL constructor params from the root
        // provider, which cannot resolve scoped services. ADO.NET connection pooling still provides
        // the main performance benefit (connection reuse). Context pooling is a micro-optimization
        // that is incompatible with scoped constructor dependencies.
        services.AddDbContext<TContext>(
            (sp, dbOptions) =>
            {
                ConfigureProvider(
                    dbOptions,
                    options,
                    provider,
                    migrationAssembly ?? typeof(TContext).Assembly.GetName().Name
                );

                // Capture audit events in this module's transactional outbox. The outbox
                // processor forwards committed events to the centralized Identity audit store.
                dbOptions.AddInterceptors(
                    sp.GetRequiredService<AuditableEntityInterceptor>(),
                    sp.GetRequiredService<AuditableEntityTransactionInterceptor>()
                );
            }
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

        // Resolve module-specific connection string, schema, and provider.
        // In single-DB mode, these all return the shared values (module overrides are ignored).
        var connectionString = options.GetConnectionString(moduleName);
        var schema = options.GetSchema(moduleName);
        var provider = options.GetModuleProvider(moduleName);

        // Create module-specific options with resolved values
        var resolvedOptions = new DatabaseOptions
        {
            Provider = provider.ToString(),
            ConnectionString = connectionString,
            Schema = schema,
            EnableRetryOnFailure = options.EnableRetryOnFailure,
            MaxRetryCount = options.MaxRetryCount,
            CommandTimeout = options.CommandTimeout,
            EnableSensitiveDataLogging = options.EnableSensitiveDataLogging,
            AllowSensitiveDataLoggingInProduction = options.AllowSensitiveDataLoggingInProduction,
            EnableDetailedErrors = options.EnableDetailedErrors,
        };

        // Register the module-specific DatabaseOptions so BaseDbContext gets the correct
        // schema/provider when THIS context is being resolved
        // Register module DbContext with scoped lifetime (see AddDatabase<T> for rationale)
        services.AddDbContext<TContext>(
            (sp, dbOptions) =>
            {
                ConfigureProvider(
                    dbOptions,
                    resolvedOptions,
                    provider,
                    migrationAssembly ?? typeof(TContext).Assembly.GetName().Name
                );

                // Capture audit events in this module's transactional outbox. The outbox
                // processor forwards committed events to the centralized Identity audit store.
                dbOptions.AddInterceptors(
                    sp.GetRequiredService<AuditableEntityInterceptor>(),
                    sp.GetRequiredService<AuditableEntityTransactionInterceptor>()
                );
            }
        );

        // Register resolved options keyed by module name
        services.AddKeyedSingleton(moduleName, resolvedOptions);

        // Register DbContext alias
        services.AddScoped<DbContext>(sp => sp.GetRequiredService<TContext>());

        return services;
    }

    /// <summary>
    /// Add an Enterprise Multi-Database Provider DbContext.
    /// This resolves the appropriate derived DbContext (SqlServer, Oracle, PostgreSql) based on configuration,
    /// so each provider maintains an isolated ModelSnapshot preventing EF Core migration conflicts.
    /// </summary>
    public static IServiceCollection AddMultiProviderDatabase<
        TBase,
        TSqlServer,
        TOracle,
        TPostgres
    >(
        this IServiceCollection services,
        IConfiguration configuration,
        string? migrationAssembly = null
    )
        where TBase : DbContext
        where TSqlServer : TBase
        where TOracle : TBase
        where TPostgres : TBase
    {
        var options = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(options);

        // Fallback to ConnectionStrings:DefaultConnection if Database section not found
        if (string.IsNullOrEmpty(options.ConnectionString))
        {
            options.ConnectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        var provider = options.GetProvider();

        // 1. Register the appropriate derived DbContext
        RegisterDerivedDbContext<TBase, TSqlServer, TOracle, TPostgres>(
            services,
            options,
            provider,
            migrationAssembly
        );

        // 2. Store options for use in DbContext
        services.AddSingleton(options);

        // 3. Register TBase as an alias for the resolved derived type
        // This is CRITICAL: repositories inject TBase, but DI provides the derived specific context
        services.AddScoped<TBase>(sp =>
            ResolveDerivedDbContext<TBase, TSqlServer, TOracle, TPostgres>(sp, provider)
        );

        // 4. Register generic DbContext alias for global UoW/repositories
        services.AddScoped<DbContext>(sp => sp.GetRequiredService<TBase>());

        return services;
    }

    /// <summary>
    /// Add an Enterprise Multi-Database Provider DbContext specifically for a Module context.
    /// Resolves the appropriate derived DbContext based on module-specific configuration.
    /// </summary>
    public static IServiceCollection AddModuleMultiProviderDatabase<
        TBase,
        TSqlServer,
        TOracle,
        TPostgres
    >(
        this IServiceCollection services,
        IConfiguration configuration,
        string moduleName,
        string? migrationAssembly = null
    )
        where TBase : DbContext
        where TSqlServer : TBase
        where TOracle : TBase
        where TPostgres : TBase
    {
        var options = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.SectionName).Bind(options);

        // Fallback to ConnectionStrings:DefaultConnection if Database section not found
        if (string.IsNullOrEmpty(options.ConnectionString))
        {
            options.ConnectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
        }

        // Resolve module-specific connection string, schema, and provider.
        // In single-DB mode, these all return the shared values (module overrides are ignored).
        var connectionString = options.GetConnectionString(moduleName);
        var schema = options.GetSchema(moduleName);
        var provider = options.GetModuleProvider(moduleName);

        // Create module-specific options with resolved values
        var resolvedOptions = new DatabaseOptions
        {
            Provider = provider.ToString(),
            ConnectionString = connectionString,
            Schema = schema,
            EnableRetryOnFailure = options.EnableRetryOnFailure,
            MaxRetryCount = options.MaxRetryCount,
            CommandTimeout = options.CommandTimeout,
            EnableSensitiveDataLogging = options.EnableSensitiveDataLogging,
            AllowSensitiveDataLoggingInProduction = options.AllowSensitiveDataLoggingInProduction,
            EnableDetailedErrors = options.EnableDetailedErrors,
        };

        // 1. Register the appropriate derived DbContext
        RegisterDerivedDbContext<TBase, TSqlServer, TOracle, TPostgres>(
            services,
            resolvedOptions,
            provider,
            migrationAssembly
        );

        // 2. Register resolved options keyed by module name
        services.AddKeyedSingleton(moduleName, resolvedOptions);

        // Also register as non-keyed fallback if not already registered
        // (first module wins — needed because DbContext constructors inject non-keyed DatabaseOptions)
        services.TryAddSingleton(resolvedOptions);

        // 3. Register TBase as an alias for the resolved derived type
        services.AddScoped<TBase>(sp =>
            ResolveDerivedDbContext<TBase, TSqlServer, TOracle, TPostgres>(sp, provider)
        );

        // 4. Register DbContext alias
        services.AddScoped<DbContext>(sp => sp.GetRequiredService<TBase>());

        return services;
    }

    /// <summary>
    /// Internal helper to register the correct derived DbContext type into DI
    /// </summary>
    private static void RegisterDerivedDbContext<TBase, TSqlServer, TOracle, TPostgres>(
        IServiceCollection services,
        DatabaseOptions options,
        DatabaseProvider provider,
        string? migrationAssembly
    )
        where TBase : DbContext
        where TSqlServer : TBase
        where TOracle : TBase
        where TPostgres : TBase
    {
        // AddDbContext is used (not Pool) to support scoping in BaseDbContext
        switch (provider)
        {
            case DatabaseProvider.SqlServer:
                services.AddDbContext<TSqlServer>(
                    (sp, dbOptions) =>
                    {
                        ConfigureProvider(
                            dbOptions,
                            options,
                            provider,
                            migrationAssembly ?? typeof(TSqlServer).Assembly.GetName().Name
                        );
                        dbOptions.AddInterceptors(
                            sp.GetRequiredService<AuditableEntityInterceptor>(),
                            sp.GetRequiredService<AuditableEntityTransactionInterceptor>()
                        );
                    }
                );
                break;
            case DatabaseProvider.Oracle:
                services.AddDbContext<TOracle>(
                    (sp, dbOptions) =>
                    {
                        ConfigureProvider(
                            dbOptions,
                            options,
                            provider,
                            migrationAssembly ?? typeof(TOracle).Assembly.GetName().Name
                        );
                        dbOptions.AddInterceptors(
                            sp.GetRequiredService<AuditableEntityInterceptor>(),
                            sp.GetRequiredService<AuditableEntityTransactionInterceptor>()
                        );
                    }
                );
                break;
            case DatabaseProvider.PostgreSql:
                services.AddDbContext<TPostgres>(
                    (sp, dbOptions) =>
                    {
                        ConfigureProvider(
                            dbOptions,
                            options,
                            provider,
                            migrationAssembly ?? typeof(TPostgres).Assembly.GetName().Name
                        );
                        dbOptions.AddInterceptors(
                            sp.GetRequiredService<AuditableEntityInterceptor>(),
                            sp.GetRequiredService<AuditableEntityTransactionInterceptor>()
                        );
                    }
                );
                break;
            default:
                throw new NotSupportedException($"Provider '{provider}' is not supported");
        }
    }

    /// <summary>
    /// Internal helper to resolve the derived context dynamically
    /// </summary>
    private static TBase ResolveDerivedDbContext<TBase, TSqlServer, TOracle, TPostgres>(
        IServiceProvider sp,
        DatabaseProvider provider
    )
        where TBase : DbContext
        where TSqlServer : TBase
        where TOracle : TBase
        where TPostgres : TBase
    {
        return provider switch
        {
            DatabaseProvider.SqlServer => sp.GetRequiredService<TSqlServer>(),
            DatabaseProvider.Oracle => sp.GetRequiredService<TOracle>(),
            DatabaseProvider.PostgreSql => sp.GetRequiredService<TPostgres>(),
            _ => throw new NotSupportedException($"Provider '{provider}' is not supported"),
        };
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
        if (dbOptions.EnableDetailedErrors)
        {
            options.EnableDetailedErrors();
        }

        // Suppress expected warnings about query filters on required child relationships,
        // and log pending model changes during runtime migration rather than throwing an exception.
        options.ConfigureWarnings(warnings =>
            warnings
                .Ignore(
                    Microsoft
                        .EntityFrameworkCore
                        .Diagnostics
                        .CoreEventId
                        .PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning
                )
                .Log(
                    Microsoft
                        .EntityFrameworkCore
                        .Diagnostics
                        .RelationalEventId
                        .PendingModelChangesWarning
                )
        );

        // Configuration-driven (never compile-time): off by default, guarded in Production.
        if (dbOptions.IsSensitiveDataLoggingEffective)
        {
            options.EnableSensitiveDataLogging();
        }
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
                sqlOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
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

                // Prevent cartesian explosion when loading multiple collection navigations
                oracleOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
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
                npgsqlOptions.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
            }
        );
    }
}

/// <summary>
/// Extension methods for registering module DbContexts in the outbox processing system.
/// </summary>
public static class OutboxContextRegistryExtensions
{
    /// <summary>
    /// Registers a module's DbContext type in the <see cref="OutboxContextRegistry"/>
    /// so the outbox processor and cleanup jobs will include this module's database.
    /// <para>
    /// Call this in each module's <c>DependencyInjection.cs</c> after registering the DbContext:
    /// <code>services.AddOutboxProcessing&lt;IdentityDbContext&gt;();</code>
    /// </para>
    /// </summary>
    public static IServiceCollection AddOutboxProcessing<TContext>(this IServiceCollection services)
        where TContext : BaseDbContext
    {
        services.AddSingleton(new OutboxContextRegistration(typeof(TContext)));
        return services;
    }

    /// <summary>
    /// Load dot env file keys/values into the configuration builder.
    /// </summary>
    public static IConfigurationBuilder LoadDotEnvFile(
        this IConfigurationBuilder configBuilder,
        string searchDirectory,
        string fileName
    )
    {
        var filePath = Path.Combine(searchDirectory, fileName);
        if (!File.Exists(filePath))
            return configBuilder;

        try
        {
            var lines = File.ReadAllLines(filePath);
            var dict = new Dictionary<string, string?>();
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith("#"))
                    continue;

                var parts = trimmed.Split('=', 2);
                if (parts.Length != 2)
                    continue;

                var key = parts[0].Trim();
                var val = parts[1].Trim();

                if (val.Length >= 2)
                {
                    if (
                        (val.StartsWith("\"") && val.EndsWith("\""))
                        || (val.StartsWith("'") && val.EndsWith("'"))
                    )
                    {
                        val = val[1..^1];
                    }
                }

                var configKey = key.Replace("__", ":");
                dict[configKey] = val;
            }

            configBuilder.AddInMemoryCollection(dict);
        }
        catch
        {
            // Fail silently
        }

        return configBuilder;
    }
}
