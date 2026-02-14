namespace Core.Application.Abstractions;

/// <summary>
/// Service discovery abstraction — resolves module names to base URLs.
/// <para>
/// In Monolith: returns null (all modules are in-process).
/// In Microservice: returns the configured service URL.
/// </para>
/// </summary>
public interface IServiceDiscovery
{
    /// <summary>
    /// Get the base URL for a module service.
    /// Returns null when the module is available in-process (monolith mode).
    /// </summary>
    string? GetServiceUrl(string moduleName);

    /// <summary>
    /// Check if a module is available in-process (monolith) or remote (microservice).
    /// </summary>
    bool IsRemote(string moduleName);

    /// <summary>
    /// Get all registered service endpoints.
    /// </summary>
    IReadOnlyDictionary<string, string> GetAllServices();
}
