namespace Core.Infrastructure.Settings;

/// <summary>
/// Cache configuration settings.
/// </summary>
public sealed class CacheSettings
{
    public const string SectionName = "Cache";

    /// <summary>
    /// Cache mode: "Memory" (default) or "Redis".
    /// </summary>
    public string Mode { get; set; } = "Memory";

    /// <summary>
    /// Required when Mode is "Redis"; registration fails rather than silently falling back to memory.
    /// </summary>
    public string? RedisConnectionString { get; set; }

    /// <summary>
    /// Default cache expiration in minutes.
    /// </summary>
    public int DefaultExpirationMinutes { get; set; } = 30;

    /// <summary>
    /// Redis instance name (prefix for keys).
    /// </summary>
    public string InstanceName { get; set; } = "app:";
}
