using System.Data.Common;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Oracle;
using Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Postgres;
using Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Oracle.ManagedDataAccess.Client;

namespace Core.Infrastructure.RowLevelSecurity.Provisioning;

/// <summary>
/// Multi-database idempotent Row-Level Security (RLS) policy provisioner supporting PostgreSQL,
/// SQL Server, and Oracle VPD. Reads physical table and column names strictly from compiled EF Core
/// <see cref="IModel"/> metadata via <see cref="RlsPolicyRegistry"/> and executes DDL over the
/// privileged <see cref="DatabaseOptions.MigrationConnectionString"/>.
/// </summary>
public sealed class RlsPolicyProvisioner : IRlsPolicyProvisioner
{
    private readonly RlsPolicyRegistry _registry;
    private readonly RlsDbContextRegistry _contextRegistry;
    private readonly IOptions<DatabaseOptions> _databaseOptions;
    private readonly ILogger<RlsPolicyProvisioner> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RlsPolicyProvisioner"/> class.
    /// </summary>
    public RlsPolicyProvisioner(
        RlsPolicyRegistry registry,
        RlsDbContextRegistry contextRegistry,
        IOptions<DatabaseOptions> databaseOptions,
        ILogger<RlsPolicyProvisioner> logger
    )
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _contextRegistry = contextRegistry
            ?? throw new ArgumentNullException(nameof(contextRegistry));
        _databaseOptions = databaseOptions
            ?? throw new ArgumentNullException(nameof(databaseOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public IReadOnlyList<RlsDdlStatement> BuildBootstrapStatements(DatabaseProvider provider) =>
        provider switch
        {
            DatabaseProvider.PostgreSql => PostgresRlsBootstrapBuilder.BuildBootstrapStatements(),
            DatabaseProvider.SqlServer =>
                SqlServerRlsBootstrapAndRoleBuilder.BuildBootstrapStatements(),
            DatabaseProvider.Oracle => OracleRlsBootstrapAndRoleBuilder.BuildBootstrapStatements(),
            _ => throw new NotSupportedException($"Unsupported RLS provider '{provider}'."),
        };

    /// <inheritdoc />
    public RlsModuleDdlPlan BuildModulePlan(
        IModel model,
        string moduleName,
        DatabaseProvider provider,
        RlsEnforcementMode mode
    )
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);

        var resolvedTables = _registry.ResolveAllFromModel(model, moduleName);
        var defaultSchema = resolvedTables.FirstOrDefault()?.Schema
            ?? _databaseOptions.Value.GetSchema(moduleName)
            ?? (
                provider == DatabaseProvider.Oracle
                    ? moduleName.ToUpperInvariant()
                    : moduleName.ToLowerInvariant()
            );

        IReadOnlyList<RlsDdlStatement> statements = provider switch
        {
            DatabaseProvider.PostgreSql => PostgresRlsModuleDdlBuilder.BuildModuleStatements(
                moduleName,
                resolvedTables,
                mode
            ),
            DatabaseProvider.SqlServer => SqlServerRlsModuleDdlBuilder.BuildModuleStatements(
                moduleName,
                resolvedTables,
                mode
            ),
            DatabaseProvider.Oracle => OracleRlsModuleDdlBuilder.BuildModuleStatements(
                moduleName,
                resolvedTables,
                mode
            ),
            _ => throw new NotSupportedException($"Unsupported RLS provider '{provider}'."),
        };

        return new RlsModuleDdlPlan(
            ModuleName: moduleName,
            Provider: provider,
            Mode: mode,
            Schema: defaultSchema,
            ResolvedTables: resolvedTables,
            Statements: statements
        );
    }

    /// <inheritdoc />
    public IReadOnlyList<RlsDdlStatement> BuildDevRoleSetupSql(
        DatabaseProvider provider,
        string appRoleName = "scripe_app",
        string migratorRoleName = "scripe_migrator",
        string? appRolePassword = null,
        string? migratorRolePassword = null,
        bool grantsOnly = false
    )
    {
        var safeAppRole = SqlIdentifier.Require(appRoleName);
        var safeMigratorRole = SqlIdentifier.Require(migratorRoleName);

        return provider switch
        {
            DatabaseProvider.PostgreSql => PostgresRlsDevRoleBuilder.BuildDevRoleSetupSql(
                safeAppRole,
                safeMigratorRole,
                appRolePassword,
                migratorRolePassword,
                grantsOnly
            ),
            DatabaseProvider.SqlServer => SqlServerRlsBootstrapAndRoleBuilder.BuildDevRoleSetupSql(
                safeAppRole,
                safeMigratorRole,
                appRolePassword,
                migratorRolePassword,
                grantsOnly
            ),
            DatabaseProvider.Oracle => OracleRlsBootstrapAndRoleBuilder.BuildDevRoleSetupSql(
                safeAppRole,
                safeMigratorRole,
                appRolePassword,
                migratorRolePassword,
                grantsOnly
            ),
            _ => throw new NotSupportedException($"Unsupported RLS provider '{provider}'."),
        };
    }

    /// <inheritdoc />
    public async Task<RlsApplyResult> ApplyAsync(
        IServiceProvider serviceProvider,
        string? moduleName,
        RlsEnforcementMode mode,
        string environmentName,
        bool dryRun = false,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var dbOptions = _databaseOptions.Value;
        var targets = _contextRegistry.ResolveTargets(moduleName);
        var primaryProvider = dbOptions.GetModuleProvider(targets.FirstOrDefault()?.ModuleName);
        var bootstrapStatements = BuildBootstrapStatements(primaryProvider);
        var errors = new List<string>();
        var moduleResults = new List<RlsModuleApplyResult>(targets.Count);
        var bootstrappedConnections = new HashSet<string>(StringComparer.Ordinal);

        foreach (var target in targets)
        {
            var result = await ApplyModuleTargetAsync(
                serviceProvider,
                dbOptions,
                target,
                mode,
                dryRun,
                bootstrappedConnections,
                errors,
                cancellationToken
            );
            moduleResults.Add(result);
        }

        return new RlsApplyResult(
            Ok: errors.Count == 0,
            Environment: environmentName,
            Provider: primaryProvider.ToString(),
            Mode: mode.ToString().ToLowerInvariant(),
            DryRun: dryRun,
            BootstrapStatementCount: bootstrapStatements.Count,
            BootstrapStatements: bootstrapStatements,
            Modules: moduleResults,
            Errors: errors
        );
    }

    /// <inheritdoc />
    public async Task<RlsDevRoleSetupResult> SetupDevRoleAsync(
        string environmentName,
        bool dryRun = false,
        string appRoleName = "scripe_app",
        string migratorRoleName = "scripe_migrator",
        string? appRolePassword = null,
        string? migratorRolePassword = null,
        bool grantsOnly = false,
        string? moduleName = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            environmentName.Equals("Production", StringComparison.OrdinalIgnoreCase)
            || environmentName.Equals("Prod", StringComparison.OrdinalIgnoreCase)
        )
        {
            return new RlsDevRoleSetupResult(
                Ok: false,
                Environment: environmentName,
                Provider: _databaseOptions.Value.GetProvider().ToString(),
                DryRun: dryRun,
                RuntimeRoleName: appRoleName,
                MigratorRoleName: migratorRoleName,
                Statements: [],
                Errors:
                [
                    "Refusing to run dev-role provisioning in Production. Provision production roles via infrastructure-as-code / DBA runbook.",
                ]
            );
        }

        var dbOptions = _databaseOptions.Value;
        if (!grantsOnly && !string.IsNullOrWhiteSpace(moduleName))
        {
            throw new InvalidOperationException("Module-scoped setup requires --grants-only.");
        }

        // Keep explicit full role creation on the original administrative target.
        // Automatic grant repair uses only registered modules and their configured databases.
        string[] targets = grantsOnly
            ? _contextRegistry
                .ResolveTargets(moduleName)
                .Select(target => target.ModuleName)
                .ToArray()
            : ["Core"];
        var statements = new List<RlsDdlStatement>();
        var errors = new List<string>();
        if (targets.Length == 0)
        {
            errors.Add("No database contexts are registered for role setup.");
        }

        var providers = new HashSet<DatabaseProvider>();
        var app = SqlIdentifier.Require(appRoleName);
        var migrator = SqlIdentifier.Require(migratorRoleName);
        var groups = targets.GroupBy(target =>
            (
                Provider: dbOptions.GetModuleProvider(target),
                Connection: dbOptions.GetMigrationConnectionString(target)
            )
        );
        foreach (var group in groups)
        {
            var provider = group.Key.Provider;
            providers.Add(provider);
            string[] schemas = group
                .Select(target => SqlIdentifier.Require(dbOptions.GetSchema(target)))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            var batch = grantsOnly
                ? BuildScopedGrants(provider, app, migrator, schemas)
                : BuildDevRoleSetupSql(
                    provider,
                    app,
                    migrator,
                    appRolePassword,
                    migratorRolePassword
                );
            statements.AddRange(batch);
            if (dryRun)
            {
                continue;
            }

            try
            {
                if (string.IsNullOrWhiteSpace(group.Key.Connection))
                {
                    errors.Add($"Missing migration connection for {group.First()}.");
                    break;
                }

                await using var conn = CreatePrivilegedConnection(provider, group.Key.Connection);
                await conn.OpenAsync(cancellationToken);
                await RlsDdlIdentifierHelper.ExecuteStatementsAsync(
                    conn,
                    batch,
                    Math.Max(dbOptions.CommandTimeout, 60),
                    cancellationToken
                );
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errors.Add($"{group.First()}: {ex.Message}");
                _logger.LogError(ex, "RLS dev role setup failed on {Provider}.", provider);
                break;
            }
        }

        return new RlsDevRoleSetupResult(
            Ok: errors.Count == 0,
            Environment: environmentName,
            Provider: string.Join(", ", providers),
            DryRun: dryRun,
            RuntimeRoleName: app,
            MigratorRoleName: migrator,
            Statements: statements,
            Errors: errors
        );
    }

    private static IReadOnlyList<RlsDdlStatement> BuildScopedGrants(
        DatabaseProvider provider,
        string app,
        string migrator,
        string[] schemas
    ) =>
        provider switch
        {
            DatabaseProvider.PostgreSql => PostgresRlsDevRoleBuilder.BuildDevRoleSetupSql(
                app,
                migrator,
                null,
                null,
                grantsOnly: true,
                schemas: schemas
            ),
            DatabaseProvider.SqlServer => SqlServerRlsBootstrapAndRoleBuilder.BuildScopedGrants(
                app,
                schemas
            ),
            DatabaseProvider.Oracle => OracleRlsBootstrapAndRoleBuilder.BuildScopedGrants(
                app,
                schemas
            ),
            _ => throw new NotSupportedException($"Unsupported database provider '{provider}'."),
        };

    internal static DbConnection CreatePrivilegedConnection(
        DatabaseProvider provider,
        string connectionString
    ) =>
        provider switch
        {
            DatabaseProvider.PostgreSql => new NpgsqlConnection(connectionString),
            DatabaseProvider.SqlServer => new SqlConnection(connectionString),
            DatabaseProvider.Oracle => new OracleConnection(connectionString),
            _ => throw new NotSupportedException($"Unsupported database provider '{provider}'."),
        };

    private async Task<RlsModuleApplyResult> ApplyModuleTargetAsync(
        IServiceProvider serviceProvider,
        DatabaseOptions dbOptions,
        RlsDbContextRegistration target,
        RlsEnforcementMode mode,
        bool dryRun,
        HashSet<string> bootstrappedConnections,
        List<string> errors,
        CancellationToken cancellationToken
    )
    {
        var provider = dbOptions.GetModuleProvider(target.ModuleName);
        var migrationConnStr = dbOptions.GetMigrationConnectionString(target.ModuleName);

        try
        {
            await using var scope = serviceProvider.CreateAsyncScope();
            var contextObj = scope.ServiceProvider.GetRequiredService(target.ContextType);
            if (contextObj is not DbContext dbContext)
            {
                throw new InvalidOperationException(
                    $"Registered RLS context type '{target.ContextType.FullName}' for module '{target.ModuleName}' is not a DbContext."
                );
            }

            var plan = BuildModulePlan(dbContext.Model, target.ModuleName, provider, mode);

            if (!dryRun)
            {
                if (string.IsNullOrWhiteSpace(migrationConnStr))
                {
                    throw new InvalidOperationException(
                        $"No connection string or MigrationConnectionString configured for module '{target.ModuleName}'."
                    );
                }

                await using var conn = CreatePrivilegedConnection(provider, migrationConnStr);
                await conn.OpenAsync(cancellationToken);

                if (bootstrappedConnections.Add(migrationConnStr))
                {
                    await RlsDdlIdentifierHelper.ExecuteStatementsAsync(
                        conn,
                        BuildBootstrapStatements(provider),
                        dbOptions.CommandTimeout,
                        cancellationToken
                    );
                }

                await RlsDdlIdentifierHelper.ExecuteStatementsAsync(
                    conn,
                    plan.Statements,
                    dbOptions.CommandTimeout,
                    cancellationToken
                );
            }

            _logger.LogInformation(
                "RLS {Action} succeeded for module '{Module}' ({Provider}, Mode={Mode}): {Protected}/{Total} tables, {Statements} statements.",
                dryRun ? "dry-run plan" : "apply",
                target.ModuleName,
                provider,
                mode,
                plan.ProtectedTableCount,
                plan.ResolvedTables.Count,
                plan.Statements.Count
            );

            return new RlsModuleApplyResult(
                ModuleName: target.ModuleName,
                Schema: plan.Schema,
                Provider: provider,
                Mode: mode,
                TotalTables: plan.ResolvedTables.Count,
                ProtectedTables: plan.ProtectedTableCount,
                StatementCount: plan.Statements.Count,
                DryRun: dryRun,
                Succeeded: true,
                Error: null,
                Statements: plan.Statements
            );
        }
        catch (Exception ex)
        {
            errors.Add($"[{target.ModuleName}] {ex.Message}");
            _logger.LogError(ex, "RLS apply failed for module '{Module}'.", target.ModuleName);

            return new RlsModuleApplyResult(
                ModuleName: target.ModuleName,
                Schema: dbOptions.GetSchema(target.ModuleName)
                    ?? target.ModuleName.ToLowerInvariant(),
                Provider: provider,
                Mode: mode,
                TotalTables: 0,
                ProtectedTables: 0,
                StatementCount: 0,
                DryRun: dryRun,
                Succeeded: false,
                Error: ex.Message,
                Statements: []
            );
        }
    }
}
