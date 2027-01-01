using System.Data.Common;
using Core.Infrastructure.RowLevelSecurity;

namespace Core.Infrastructure.Database;

/// <summary>
/// Supported database providers
/// </summary>
public enum DatabaseProvider
{
    SqlServer,
    Oracle,
    PostgreSql,
}

/// <summary>
/// Database configuration - single source of truth.
/// Supports two modes:
///   "Multi"  (default) — modules can have their own databases via Database.Modules overrides
///   "Single" — all modules share the physical database (ConnectionString), while strictly retaining their own isolated schemas
/// </summary>
public class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Database isolation mode:
    ///   "Single" — all modules share one physical database while maintaining isolated schemas
    ///   "Multi"  — modules can point to independent databases (default, backward-compatible)
    /// </summary>
    public string Mode { get; set; } = "Multi";

    /// <summary>
    /// Whether single-database mode is active.
    /// When true, all modules share the physical ConnectionString while strictly enforcing per-module isolated schemas.
    /// </summary>
    public bool IsSingleDatabase => Mode.Equals("Single", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Database provider (SqlServer, Oracle, PostgreSql)
    /// If not specified, auto-detects from connection string
    /// </summary>
    public string Provider { get; set; } = "Auto";

    /// <summary>
    /// Runtime application connection string (uses a restricted, non-bypass RLS database role).
    /// </summary>
    public string ConnectionString { get; set; } = "";

    /// <summary>
    /// Optional privileged connection string used strictly for EF Core migrations, DDL provisioning,
    /// and RLS policy management (for example, direct <c>:5432</c> PostgreSQL session mode rather than
    /// <c>:6543</c> Supavisor transaction pooling). Falls back to <see cref="ConnectionString"/> when empty.
    /// </summary>
    public string? MigrationConnectionString { get; set; }

    /// <summary>
    /// Multi-tenant database Row-Level Security enforcement and verification options.
    /// </summary>
    public RowLevelSecurityOptions RowLevelSecurity { get; set; } = new();

    /// <summary>
    /// Enable retry on transient failures.
    /// NOTE: When true, EF Core configures a RetryingExecutionStrategy which blocks user-initiated
    /// transactions (BeginTransactionAsync). Defaults to false so UnitOfWork transactions work.
    /// </summary>
    public bool EnableRetryOnFailure { get; set; } = false;

    /// <summary>
    /// Max retry count for transient failures
    /// </summary>
    public int MaxRetryCount { get; set; } = 3;

    /// <summary>
    /// Command timeout in seconds
    /// </summary>
    public int CommandTimeout { get; set; } = 30;

    /// <summary>
    /// Log real parameter values and entity data in EF Core logs/exceptions (PII, tenant IDs, payloads).
    /// Defaults to false (secure by default). Enable only in Development via configuration
    /// (<c>Database:EnableSensitiveDataLogging</c> or env var <c>Database__EnableSensitiveDataLogging</c>).
    /// Ignored in Production unless <see cref="AllowSensitiveDataLoggingInProduction"/> is also true.
    /// </summary>
    public bool EnableSensitiveDataLogging { get; set; } = false;

    /// <summary>
    /// Break-glass switch permitting <see cref="EnableSensitiveDataLogging"/> in Production
    /// (e.g. short-lived incident diagnosis). Defaults to false; every use should be audited.
    /// </summary>
    public bool AllowSensitiveDataLoggingInProduction { get; set; } = false;

    /// <summary>
    /// Include detailed EF Core diagnostics (e.g. column/property names) in exception messages.
    /// Defaults to false; recommended only in non-production environments.
    /// </summary>
    public bool EnableDetailedErrors { get; set; } = false;

    /// <summary>
    /// Effective sensitive-data logging decision after applying the production guard.
    /// </summary>
    public bool IsSensitiveDataLoggingEffective
    {
        get
        {
            if (!EnableSensitiveDataLogging)
                return false;

            var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
                ?? "Production";

            return !env.Equals("Production", StringComparison.OrdinalIgnoreCase)
                || AllowSensitiveDataLoggingInProduction;
        }
    }

    /// <summary>
    /// Schema name (for multi-schema support)
    /// </summary>
    public string? Schema { get; set; }

    /// <summary>
    /// Per-module database overrides.
    /// When a module has its own entry here, it uses a separate connection string/schema.
    /// <example>
    /// "Modules": {
    ///   "Identity": { "ConnectionString": "...", "Schema": "IDENTITY" },
    ///   "Inventory": { "ConnectionString": "...", "Schema": "INVENTORY" }
    /// }
    /// </example>
    /// </summary>
    public Dictionary<string, ModuleDatabaseOptions> Modules { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Get the connection string for a specific module.
    /// In Single mode, always returns the shared connection string.
    /// In Multi mode, falls back to the shared connection string if no module-specific override exists.
    /// </summary>
    public string GetConnectionString(string? moduleName = null)
    {
        // Single-DB mode: always use the shared connection string
        if (IsSingleDatabase)
            return ConnectionString;

        if (
            !string.IsNullOrEmpty(moduleName)
            && Modules.TryGetValue(moduleName, out var moduleOpts)
            && !string.IsNullOrEmpty(moduleOpts.ConnectionString)
        )
        {
            return moduleOpts.ConnectionString;
        }

        return ConnectionString;
    }

    /// <summary>
    /// Gets the privileged migration/DDL connection string for a specific module.
    /// In Single mode, returns the shared <see cref="MigrationConnectionString"/> if configured,
    /// otherwise <see cref="ConnectionString"/>.
    /// In Multi mode, prefers the module's <see cref="ModuleDatabaseOptions.MigrationConnectionString"/>,
    /// then the module's own <see cref="ModuleDatabaseOptions.ConnectionString"/> (if isolated),
    /// then the shared <see cref="MigrationConnectionString"/>, and finally <see cref="ConnectionString"/>.
    /// </summary>
    public string GetMigrationConnectionString(string? moduleName = null)
    {
        if (IsSingleDatabase)
        {
            return !string.IsNullOrWhiteSpace(MigrationConnectionString)
                ? MigrationConnectionString
                : ConnectionString;
        }

        if (
            !string.IsNullOrEmpty(moduleName) && Modules.TryGetValue(moduleName, out var moduleOpts)
        )
        {
            if (!string.IsNullOrWhiteSpace(moduleOpts.MigrationConnectionString))
                return moduleOpts.MigrationConnectionString;

            if (!string.IsNullOrWhiteSpace(moduleOpts.ConnectionString))
                return moduleOpts.ConnectionString;
        }

        return !string.IsNullOrWhiteSpace(MigrationConnectionString)
            ? MigrationConnectionString
            : ConnectionString;
    }

    /// <summary>
    /// Get the schema for a specific module.
    /// Preserves per-module schema isolation in both Single and Multi database modes.
    /// 1. If the module has an explicit schema override configured in <see cref="Modules"/>, returns that schema.
    /// 2. If <paramref name="moduleName"/> is provided, returns the provider-aware module schema convention
    ///    (uppercase for Oracle, lowercase for PostgreSQL and SQL Server).
    /// 3. Otherwise, returns the shared <see cref="Schema"/>.
    /// </summary>
    public string? GetSchema(string? moduleName = null)
    {
        // 1. Explicit module schema override from configuration
        if (
            !string.IsNullOrEmpty(moduleName)
            && Modules.TryGetValue(moduleName, out var moduleOpts)
            && !string.IsNullOrEmpty(moduleOpts.Schema)
        )
        {
            return moduleOpts.Schema;
        }

        // 2. Module default isolated schema (Provider-aware casing)
        if (!string.IsNullOrEmpty(moduleName))
        {
            var provider = GetModuleProvider(moduleName);
            return provider switch
            {
                DatabaseProvider.Oracle => moduleName.ToUpperInvariant(),
                _ => moduleName.ToLowerInvariant(),
            };
        }

        return Schema;
    }

    /// <summary>
    /// Get the resolved database provider (shared/global).
    /// </summary>
    public DatabaseProvider GetProvider()
    {
        if (Enum.TryParse<DatabaseProvider>(Provider, true, out var provider))
        {
            return provider;
        }

        // Auto-detect from connection string
        return DetectProvider(ConnectionString);
    }

    /// <summary>
    /// Get the resolved provider for a specific module.
    /// In Single mode, always returns the shared provider.
    /// In Multi mode, checks for a module-specific provider override first.
    /// </summary>
    public DatabaseProvider GetModuleProvider(string? moduleName = null)
    {
        if (IsSingleDatabase)
            return GetProvider();

        if (
            !string.IsNullOrEmpty(moduleName)
            && Modules.TryGetValue(moduleName, out var moduleOpts)
            && !string.IsNullOrEmpty(moduleOpts.Provider)
            && Enum.TryParse<DatabaseProvider>(moduleOpts.Provider, true, out var moduleProvider)
        )
        {
            return moduleProvider;
        }

        return GetProvider();
    }

    /// <summary>
    /// Auto-detect database provider from connection string
    /// </summary>
    private static DatabaseProvider DetectProvider(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return DatabaseProvider.SqlServer;

        // Inspect keys only. Quoted values can contain semicolons and provider-like text.
        var settings = new DbConnectionStringBuilder { ConnectionString = connectionString };
        if (
            settings.ContainsKey("Host")
            || (settings.TryGetValue("Port", out var port) && port is "5432")
        )
            return DatabaseProvider.PostgreSql;

        // Data Source and User ID are shared by SQL Server and Oracle.
        if (
            settings.ContainsKey("Data Source")
            && settings.ContainsKey("User ID")
            && !settings.ContainsKey("Server")
            && !settings.ContainsKey("Initial Catalog")
            && !settings.ContainsKey("Database")
            && !settings.ContainsKey("Integrated Security")
            && !settings.ContainsKey("Trusted_Connection")
            && !settings.ContainsKey("TrustServerCertificate")
            && !settings.ContainsKey("MultipleActiveResultSets")
        )
            return DatabaseProvider.Oracle;

        return DatabaseProvider.SqlServer;
    }
}
