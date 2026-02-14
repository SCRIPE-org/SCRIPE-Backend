namespace Core.Infrastructure.Database;

/// <summary>
/// Per-module database configuration override.
/// When defined, the module uses its own connection string/schema instead of the shared one.
/// </summary>
public class ModuleDatabaseOptions
{
    /// <summary>
    /// Module-specific connection string. If empty, falls back to shared.
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Module-specific schema. If empty, falls back to shared.
    /// </summary>
    public string? Schema { get; set; }

    /// <summary>
    /// Override provider for this module (optional). If empty, uses shared provider.
    /// </summary>
    public string? Provider { get; set; }
}
