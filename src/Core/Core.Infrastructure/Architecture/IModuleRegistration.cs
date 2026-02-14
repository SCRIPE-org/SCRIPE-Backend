namespace Core.Infrastructure.Architecture;

/// <summary>
/// Interface for module self-registration into the <see cref="ModuleRegistry"/>.
/// Each module implements this to declare its name, route prefix, and version.
/// Registration is called during application startup.
/// </summary>
public interface IModuleRegistration
{
    /// <summary>
    /// Register this module in the central registry.
    /// </summary>
    void Register(ModuleRegistry registry);
}
