namespace Core.Application.Abstractions;

/// <summary>
/// Describes a module's identity and capabilities for the architecture toggle.
/// Each module implements this to participate in service discovery and health checks.
/// </summary>
public interface IModuleDescriptor
{
    /// <summary>
    /// Unique module name (e.g. "Identity", "Inventory")
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// API route prefix (e.g. "/api/v1/identity")
    /// </summary>
    string RoutePrefix { get; }

    /// <summary>
    /// Module version
    /// </summary>
    string Version { get; }
}
