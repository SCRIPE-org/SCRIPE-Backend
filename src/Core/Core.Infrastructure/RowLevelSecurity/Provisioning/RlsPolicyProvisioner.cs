using System.Data.Common;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
using Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Oracle;
using Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.Postgres;
using Core.Infrastructure.RowLevelSecurity.Provisioning.Providers.SqlServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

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
        string? migratorRolePassword = null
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
                migratorRolePassword
            ),
            DatabaseProvider.SqlServer => SqlServerRlsBootstrapAndRoleBuilder.BuildDevRoleSetupSql(
                safeAppRole,
                safeMigratorRole,
                appRolePassword,
                migratorRolePassword
            ),
            DatabaseProvider.Oracle => OracleRlsBootstrapAndRoleBuilder.BuildDevRoleSetupSql(
                safeAppRole,
                safeMigratorRole,
                appRolePassword,
                migratorRolePassword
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
        var provider = dbOptions.GetProvider();
        var statements = BuildDevRoleSetupSql(
            provider,
            appRoleName,
            migratorRoleName,
            appRolePassword,
            migratorRolePassword
        );

        if (dryRun)
        {
            return new RlsDevRoleSetupResult(
                Ok: true,
                Environment: environmentName,
                Provider: provider.ToString(),
                DryRun: true,
                RuntimeRoleName: appRoleName,
                MigratorRoleName: migratorRoleName,
                Statements: statements,
                Errors: []
            );
        }

        var errors = new List<string>();
        try
        {
            var migrationConnStr = dbOptions.GetMigrationConnectionString("Core");
            if (string.IsNullOrWhiteSpace(migrationConnStr))
            {
                throw new InvalidOperationException(
                    "Database:MigrationConnectionString (or ConnectionString) must be configured to provision development roles."
                );
            }

            await using var conn = RlsDdlIdentifierHelper.CreatePrivilegedConnection(
                provider,
                migrationConnStr
            );
            await conn.OpenAsync(cancellationToken);
            await RlsDdlIdentifierHelper.ExecuteStatementsAsync(
                conn,
                statements,
                Math.Max(dbOptions.CommandTimeout, 60),
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            errors.Add(ex.Message);
            _logger.LogError(ex, "RLS dev role setup failed on {Provider}.", provider);
        }

        return new RlsDevRoleSetupResult(
            Ok: errors.Count == 0,
            Environment: environmentName,
            Provider: provider.ToString(),
            DryRun: false,
            RuntimeRoleName: appRoleName,
            MigratorRoleName: migratorRoleName,
            Statements: statements,
            Errors: errors
        );
    }

    internal static DbConnection CreatePrivilegedConnection(
        DatabaseProvider provider,
        string connectionString
    ) => RlsDdlIdentifierHelper.CreatePrivilegedConnection(provider, connectionString);

    internal static string ComputeDeterministicHash8(string input) =>
        RlsDdlIdentifierHelper.ComputeDeterministicHash8(input);

    internal static string ValidateIdentifier(string identifier, string paramName) =>
        RlsDdlIdentifierHelper.ValidateIdentifier(identifier, paramName);

    internal static string QuotePg(string identifier) => RlsDdlIdentifierHelper.QuotePg(identifier);

    internal static string QuoteSqlServer(string identifier) =>
        RlsDdlIdentifierHelper.QuoteSqlServer(identifier);

    internal static string QuoteOracle(string identifier) =>
        RlsDdlIdentifierHelper.QuoteOracle(identifier);

    internal static string EscapeSqlLiteral(string value) =>
        RlsDdlIdentifierHelper.EscapeSqlLiteral(value);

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

                await using var conn = RlsDdlIdentifierHelper.CreatePrivilegedConnection(
                    provider,
                    migrationConnStr
                );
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
