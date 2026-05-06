namespace Core.Application.Abstractions.Seeding;

/// <summary>
/// Contract for modules to declare their own permission definitions.
/// Implement this interface in each module's Infrastructure layer and register
/// as a Singleton in DI. The PermissionSeeder auto-discovers all implementations
/// via IServiceProvider.GetServices&lt;IModulePermissionProvider&gt;() on startup.
///
/// Usage:
///   services.AddSingleton&lt;IModulePermissionProvider, MyModulePermissionProvider&gt;();
/// </summary>
public interface IModulePermissionProvider
{
    /// <summary>
    /// The module name (e.g. "Identity", "CRM", "Compliance").
    /// Used for logging and RequiredModule tagging.
    /// </summary>
    string ModuleName { get; }

    /// <summary>
    /// Returns the complete list of permission definitions for this module.
    /// Called once per startup during the permission sync process.
    /// Must be side-effect free and deterministic.
    /// </summary>
    IReadOnlyList<PermissionDefinition> GetPermissions();
}
