namespace Core.Infrastructure.Architecture;

/// <summary>
/// Marks a controller as belonging to a specific module.
/// Used by <see cref="ModuleControllerFeatureProvider"/> to filter controllers
/// based on the MODULE_NAME environment variable in microservice mode.
/// When MODULE_NAME is not set (monolith mode), all controllers are loaded.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public class BelongsToModuleAttribute : Attribute
{
    /// <summary>
    /// The module name this controller belongs to (e.g. "Identity", "Inventory", "Orders")
    /// </summary>
    public string ModuleName { get; }

    public BelongsToModuleAttribute(string moduleName)
    {
        ModuleName = moduleName;
    }
}
