namespace Core.Infrastructure.Database;

/// <summary>
/// Supported database providers
/// </summary>
public enum DatabaseProvider
{
    SqlServer,
    Oracle,
    PostgreSql
}

/// <summary>
/// Database configuration - single source of truth
/// </summary>
public class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Database provider (SqlServer, Oracle, PostgreSql)
    /// If not specified, auto-detects from connection string
    /// </summary>
    public string Provider { get; set; } = "Auto";

    /// <summary>
    /// Connection string
    /// </summary>
    public string ConnectionString { get; set; } = "";

    /// <summary>
    /// Enable retry on transient failures
    /// </summary>
    public bool EnableRetryOnFailure { get; set; } = true;

    /// <summary>
    /// Max retry count for transient failures
    /// </summary>
    public int MaxRetryCount { get; set; } = 3;

    /// <summary>
    /// Command timeout in seconds
    /// </summary>
    public int CommandTimeout { get; set; } = 30;

    /// <summary>
    /// Schema name (for multi-schema support)
    /// </summary>
    public string? Schema { get; set; }

    /// <summary>
    /// Get the resolved database provider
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
    /// Auto-detect database provider from connection string
    /// </summary>
    private static DatabaseProvider DetectProvider(string connectionString)
    {
        if (string.IsNullOrEmpty(connectionString))
            return DatabaseProvider.SqlServer;

        var lower = connectionString.ToLowerInvariant();

        if (lower.Contains("data source=") && lower.Contains("user id=") && !lower.Contains("server="))
            return DatabaseProvider.Oracle;

        if (lower.Contains("host=") || lower.Contains("port=5432"))
            return DatabaseProvider.PostgreSql;

        return DatabaseProvider.SqlServer;
    }
}
