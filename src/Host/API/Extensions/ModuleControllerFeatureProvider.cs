
using System.Reflection;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace API.Extensions;

/// <summary>
/// Filters controllers based on the MODULE_NAME environment variable.
/// <list type="bullet">
///   <item>If MODULE_NAME is "Gateway" → removes ALL controllers (Gateway is YARP-only, no business endpoints)</item>
///   <item>If MODULE_NAME is set to a module name → keeps only controllers with matching [BelongsToModule] attribute</item>
///   <item>If MODULE_NAME is empty/not set (monolith) → keeps ALL controllers (no filtering)</item>
/// </list>
/// </summary>
public class ModuleControllerFeatureProvider : IApplicationFeatureProvider<ControllerFeature>
{
    private readonly string? _activeModule;

    public ModuleControllerFeatureProvider()
    {
        _activeModule = Environment.GetEnvironmentVariable("MODULE_NAME");
    }

    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        // Monolith mode: no MODULE_NAME set → load everything
        if (string.IsNullOrEmpty(_activeModule))
            return;

        // Gateway mode: remove ALL controllers (it only proxies via YARP)
        if (_activeModule.Equals("Gateway", StringComparison.OrdinalIgnoreCase))
        {
            feature.Controllers.Clear();
            return;
        }

        // Microservice mode: keep only controllers belonging to this module
        var controllersToRemove = new List<TypeInfo>();

        foreach (var controller in feature.Controllers)
        {
            var moduleAttr = controller.GetCustomAttribute<BelongsToModuleAttribute>();

            // Remove controllers that don't have the attribute or belong to a different module
            if (
                moduleAttr == null
                || !moduleAttr.ModuleName.Equals(_activeModule, StringComparison.OrdinalIgnoreCase)
            )
            {
                controllersToRemove.Add(controller);
            }
        }

        foreach (var controller in controllersToRemove)
        {
            feature.Controllers.Remove(controller);
        }
    }
}
