using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Core.Infrastructure.Database;

/// <summary>
/// Creates privileged, interceptor-free <see cref="BaseDbContext"/> instances backed by
/// <see cref="DatabaseOptions.GetMigrationConnectionString"/> so EF Core migrations and
/// startup DDL (<c>MigrateAsync</c>, schema creation, guardian triggers) never execute under
/// the least-privilege runtime RLS role (for example, <c>scripe_app</c>) or through runtime
/// RLS command/write-guard interceptors.
/// </summary>
public static class MigratorDbContextFactory
{
    /// <summary>
    /// Creates a privileged, interceptor-free instance of the concrete provider DbContext
    /// matching <paramref name="runtimeContext"/>, or returns <see langword="null"/> for
    /// non-relational, SQLite, or connection-less test contexts.
    /// </summary>
    /// <typeparam name="TContext">Base or derived module DbContext type.</typeparam>
    /// <param name="serviceProvider">Scoped service provider used for configuration and optional DbContext dependencies.</param>
    /// <param name="runtimeContext">The scoped runtime DbContext whose provider, module, and migration assembly should be mirrored.</param>
    /// <param name="hasDedicatedMigrationConnection">
    /// Set to <see langword="true"/> when a dedicated <c>Database:MigrationConnectionString</c>
    /// (distinct from the runtime connection string) was resolved for this module.
    /// </param>
    /// <returns>
    /// A newly created migrator DbContext instance owned by the caller (must be disposed), or
    /// <see langword="null"/> when the caller should fall back to <paramref name="runtimeContext"/>.
    /// </returns>
    public static TContext? CreateForMigration<TContext>(
        IServiceProvider serviceProvider,
        TContext runtimeContext,
        out bool hasDedicatedMigrationConnection
    )
        where TContext : BaseDbContext
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        ArgumentNullException.ThrowIfNull(runtimeContext);

        hasDedicatedMigrationConnection = false;

        if (!runtimeContext.Database.IsRelational())
        {
            return null;
        }

        var provider = ResolveProvider(runtimeContext.Database.ProviderName);
        if (provider is null)
        {
            return null;
        }

        var moduleName = runtimeContext.ResolvedModuleName;
        var rootOptions = ResolveDatabaseOptions(serviceProvider, runtimeContext, moduleName);
        var runtimeConnStr =
            runtimeContext.Database.GetConnectionString()
            ?? rootOptions.GetConnectionString(moduleName);
        var configuredMigrationConnStr = rootOptions.GetMigrationConnectionString(moduleName);

        var effectiveMigrationConnStr = !string.IsNullOrWhiteSpace(configuredMigrationConnStr)
            ? configuredMigrationConnStr
            : runtimeConnStr;

        if (string.IsNullOrWhiteSpace(effectiveMigrationConnStr))
        {
            return null;
        }

        hasDedicatedMigrationConnection =
            !string.IsNullOrWhiteSpace(configuredMigrationConnStr)
            && !string.Equals(configuredMigrationConnStr, runtimeConnStr, StringComparison.Ordinal);

        var concreteType = runtimeContext.GetType();
        var existingOptions = runtimeContext.GetService<IDbContextOptions>();
        var relationalExt = RelationalOptionsExtension.Extract(existingOptions);
        var migrationsAssembly =
            relationalExt?.MigrationsAssembly ?? concreteType.Assembly.GetName().Name;

        var migrationDbOptions = new DatabaseOptions
        {
            Mode = rootOptions.Mode,
            Provider = provider.Value.ToString(),
            ConnectionString = effectiveMigrationConnStr,
            MigrationConnectionString = effectiveMigrationConnStr,
            RowLevelSecurity = rootOptions.RowLevelSecurity,
            Schema = rootOptions.GetSchema(moduleName) ?? rootOptions.Schema,
            Modules = rootOptions.Modules,
            EnableRetryOnFailure = rootOptions.EnableRetryOnFailure,
            MaxRetryCount = rootOptions.MaxRetryCount,
            CommandTimeout = rootOptions.CommandTimeout,
            EnableSensitiveDataLogging = rootOptions.EnableSensitiveDataLogging,
            AllowSensitiveDataLoggingInProduction =
                rootOptions.AllowSensitiveDataLoggingInProduction,
            EnableDetailedErrors = rootOptions.EnableDetailedErrors,
        };

        var optionsBuilderType = typeof(DbContextOptionsBuilder<>).MakeGenericType(concreteType);
        var optionsBuilder = (DbContextOptionsBuilder)Activator.CreateInstance(optionsBuilderType)!;

        DatabaseExtensions.ConfigureProviderForMigration(
            optionsBuilder,
            migrationDbOptions,
            provider.Value,
            migrationsAssembly
        );

        var instance = ActivatorUtilities.CreateInstance(
            serviceProvider,
            concreteType,
            optionsBuilder.Options,
            migrationDbOptions
        );

        return (TContext)instance;
    }

    /// <summary>
    /// Ensures the module schema exists (optional) and applies pending EF Core migrations using a
    /// privileged, interceptor-free migrator DbContext. Fails loudly with an actionable configuration
    /// message if DDL is denied because <c>Database:MigrationConnectionString</c> is missing under a
    /// least-privilege runtime role (such as <c>scripe_app</c>).
    /// </summary>
    public static async Task EnsureSchemaAndMigrateAsync<TContext>(
        IServiceProvider serviceProvider,
        TContext runtimeContext,
        CancellationToken cancellationToken = default,
        bool ensureSchema = true
    )
        where TContext : BaseDbContext
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        ArgumentNullException.ThrowIfNull(runtimeContext);

        if (!runtimeContext.Database.IsRelational())
        {
            return;
        }

        await using var migratorContext = CreateForMigration(
            serviceProvider,
            runtimeContext,
            out var hasDedicatedMigrationConnection
        );
        var targetContext = migratorContext ?? runtimeContext;

        try
        {
            if (ensureSchema)
            {
                await targetContext.EnsureSchemaCreatedAsync(cancellationToken);
            }

            await targetContext.Database.MigrateAsync(cancellationToken);
        }
        catch (Exception ex) when (BaseDbContext.IsLeastPrivilegeDdlDenied(ex))
        {
            throw CreateActionableMigrationPermissionException(
                runtimeContext.ResolvedModuleName ?? typeof(TContext).Name,
                hasDedicatedMigrationConnection,
                ex
            );
        }
    }

    /// <summary>
    /// Creates an actionable exception explaining why startup migration or DDL was denied.
    /// </summary>
    public static InvalidOperationException CreateActionableMigrationPermissionException(
        string moduleName,
        bool hasDedicatedMigrationConnection,
        Exception innerException
    )
    {
        if (!hasDedicatedMigrationConnection)
        {
            return new InvalidOperationException(
                $"Startup migration/DDL for module '{moduleName}' was denied because the runtime database role "
                    + "is least-privilege (e.g. 'scripe_app') and no dedicated 'Database:MigrationConnectionString' is configured. "
                    + "Configure 'Database:MigrationConnectionString' (env var 'Database__MigrationConnectionString' or "
                    + $"'Database:Modules:{moduleName}:MigrationConnectionString') with the privileged migrator role "
                    + "(e.g. 'scripe_migrator' on direct session mode :5432), or set 'SeedDatabase:Enabled=false' "
                    + "when running pre-migrated containers.",
                innerException
            );
        }

        return new InvalidOperationException(
            $"Startup migration/DDL for module '{moduleName}' was denied even when using the configured "
                + "'Database:MigrationConnectionString'. Verify that the migrator database role owns the module schema "
                + "and holds DDL/migration privileges.",
            innerException
        );
    }

    private static DatabaseOptions ResolveDatabaseOptions(
        IServiceProvider serviceProvider,
        BaseDbContext runtimeContext,
        string? moduleName
    )
    {
        var boundOptions = serviceProvider.GetService<IOptions<DatabaseOptions>>()?.Value;
        if (
            boundOptions is not null
            && (
                !string.IsNullOrWhiteSpace(boundOptions.MigrationConnectionString)
                || !string.IsNullOrWhiteSpace(boundOptions.ConnectionString)
                || boundOptions.Modules.Count > 0
            )
        )
        {
            return boundOptions;
        }

        if (!string.IsNullOrWhiteSpace(moduleName))
        {
            var keyed = serviceProvider.GetKeyedService<DatabaseOptions>(moduleName);
            if (keyed is not null)
            {
                return keyed;
            }
        }

        return serviceProvider.GetService<DatabaseOptions>()
            ?? runtimeContext.ResolvedDatabaseOptions;
    }

    private static DatabaseProvider? ResolveProvider(string? providerName)
    {
        if (string.IsNullOrWhiteSpace(providerName))
        {
            return null;
        }

        if (
            providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
            || providerName.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase)
        )
        {
            return DatabaseProvider.PostgreSql;
        }

        if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            return DatabaseProvider.SqlServer;
        }

        if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
        {
            return DatabaseProvider.Oracle;
        }

        return null;
    }
}
