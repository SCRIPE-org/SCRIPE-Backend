namespace Core.Infrastructure.Architecture;

/// <summary>
/// Configuration for service discovery — maps module names to URLs.
/// Only used in Microservice mode.
/// </summary>
public class ServiceDiscoveryOptions
{
    public const string SectionName = "ServiceDiscovery";

    /// <summary>
    /// Map of module name → base URL.
    /// <example>
    /// "Identity" → "https://identity-svc:5001"
    /// "Inventory" → "https://inventory-svc:5002"
    /// </example>
    /// </summary>
    public Dictionary<string, string> Services { get; set; } =
        new(StringComparer.OrdinalIgnoreCase);
}
