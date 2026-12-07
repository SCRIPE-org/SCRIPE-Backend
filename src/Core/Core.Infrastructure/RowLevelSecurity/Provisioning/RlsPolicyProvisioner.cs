using System.Data;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Database;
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
public sealed partial class RlsPolicyProvisioner : IRlsPolicyProvisioner
{
    private const string EmptyGuidLiteral = "00000000-0000-0000-0000-000000000000";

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
        _contextRegistry =
            contextRegistry ?? throw new ArgumentNullException(nameof(contextRegistry));
        _databaseOptions =
            databaseOptions ?? throw new ArgumentNullException(nameof(databaseOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public IReadOnlyList<RlsDdlStatement> BuildBootstrapStatements(DatabaseProvider provider) =>
        provider switch
        {
            DatabaseProvider.PostgreSql => BuildPostgresBootstrapStatements(),
            DatabaseProvider.SqlServer => BuildSqlServerBootstrapStatements(),
            DatabaseProvider.Oracle => BuildOracleBootstrapStatements(),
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
        var defaultSchema =
            resolvedTables.FirstOrDefault()?.Schema
            ?? _databaseOptions.Value.GetSchema(moduleName)
            ?? (provider == DatabaseProvider.Oracle ? moduleName.ToUpperInvariant() : moduleName.ToLowerInvariant());

        IReadOnlyList<RlsDdlStatement> statements = provider switch
        {
            DatabaseProvider.PostgreSql => BuildPostgresModuleStatements(
                moduleName,
                resolvedTables,
                mode
            ),
            DatabaseProvider.SqlServer => BuildSqlServerModuleStatements(
                moduleName,
                resolvedTables,
                mode
            ),
            DatabaseProvider.Oracle => BuildOracleModuleStatements(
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
            DatabaseProvider.PostgreSql => BuildPostgresDevRoleSetupSql(
                safeAppRole,
                safeMigratorRole,
                appRolePassword,
                migratorRolePassword
            ),
            DatabaseProvider.SqlServer => BuildSqlServerDevRoleSetupSql(
                safeAppRole,
                safeMigratorRole,
                appRolePassword,
                migratorRolePassword
            ),
            DatabaseProvider.Oracle => BuildOracleDevRoleSetupSql(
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

        // Track which physical connection strings have already received bootstrap DDL
        var bootstrappedConnections = new HashSet<string>(StringComparer.Ordinal);

        foreach (var target in targets)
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
                        var providerBootstrap = BuildBootstrapStatements(provider);
                        await ExecuteStatementsAsync(
                            conn,
                            providerBootstrap,
                            dbOptions.CommandTimeout,
                            cancellationToken
                        );
                    }

                    await ExecuteStatementsAsync(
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

                moduleResults.Add(
                    new RlsModuleApplyResult(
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
                    )
                );
            }
            catch (Exception ex)
            {
                var errMsg = $"[{target.ModuleName}] {ex.Message}";
                errors.Add(errMsg);
                _logger.LogError(ex, "RLS apply failed for module '{Module}'.", target.ModuleName);

                moduleResults.Add(
                    new RlsModuleApplyResult(
                        ModuleName: target.ModuleName,
                        Schema: dbOptions.GetSchema(target.ModuleName) ?? target.ModuleName.ToLowerInvariant(),
                        Provider: provider,
                        Mode: mode,
                        TotalTables: 0,
                        ProtectedTables: 0,
                        StatementCount: 0,
                        DryRun: dryRun,
                        Succeeded: false,
                        Error: ex.Message,
                        Statements: []
                    )
                );
            }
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

            await using var conn = CreatePrivilegedConnection(provider, migrationConnStr);
            await conn.OpenAsync(cancellationToken);
            await ExecuteStatementsAsync(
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
    ) =>
        provider switch
        {
            DatabaseProvider.PostgreSql => new NpgsqlConnection(connectionString),
            DatabaseProvider.SqlServer => new SqlConnection(connectionString),
            DatabaseProvider.Oracle => new OracleConnection(connectionString),
            _ => throw new NotSupportedException($"Unsupported database provider '{provider}'."),
        };

    private static async Task ExecuteStatementsAsync(
        DbConnection connection,
        IReadOnlyList<RlsDdlStatement> statements,
        int commandTimeoutSeconds,
        CancellationToken cancellationToken
    )
    {
        foreach (var stmt in statements)
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandType = CommandType.Text;
            cmd.CommandText = stmt.Sql;
            cmd.CommandTimeout = Math.Max(commandTimeoutSeconds, 60);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Computes a deterministic 8-character uppercase hexadecimal SHA-256 hash suffix for generating
    /// compact, collision-resistant SQL Server TVF and Oracle (<c>&lt;= 30</c>-char) identifiers.
    /// </summary>
    internal static string ComputeDeterministicHash8(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input.ToUpperInvariant()));
        return Convert.ToHexString(bytes, 0, 4);
    }

    /// <summary>
    /// Validates an EF Core physical SQL identifier (allowing standard letters, digits, underscores,
    /// and up to 128 chars for SQL Server/Oracle/PostgreSQL physical names).
    /// </summary>
    internal static string ValidateIdentifier(string identifier, string paramName)
    {
        if (string.IsNullOrWhiteSpace(identifier) || identifier.Length > 128)
        {
            throw new ArgumentException(
                $"Invalid SQL identifier '{identifier}' (empty or exceeds 128 characters).",
                paramName
            );
        }

        foreach (var ch in identifier)
        {
            if (!(char.IsLetterOrDigit(ch) || ch == '_' || ch == '$'))
            {
                throw new ArgumentException(
                    $"Unsafe character '{ch}' in SQL identifier '{identifier}'.",
                    paramName
                );
            }
        }

        if (char.IsDigit(identifier[0]))
        {
            throw new ArgumentException(
                $"SQL identifier '{identifier}' cannot start with a digit.",
                paramName
            );
        }

        return identifier;
    }

    internal static string QuotePg(string identifier) =>
        $"\"{ValidateIdentifier(identifier, nameof(identifier))}\"";

    internal static string QuoteSqlServer(string identifier) =>
        $"[{ValidateIdentifier(identifier, nameof(identifier))}]";

    internal static string QuoteOracle(string identifier) =>
        $"\"{ValidateIdentifier(identifier, nameof(identifier))}\"";

    internal static string EscapeSqlLiteral(string value) => value.Replace("'", "''", StringComparison.Ordinal);
}
