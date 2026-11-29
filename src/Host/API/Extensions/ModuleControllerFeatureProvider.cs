using System.Reflection;
using Core.Infrastructure.Architecture;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Configuration;

namespace API.Extensions;

/// <summary>
/// Filters controllers based on the MODULE_NAME environment variable and appsettings ServerRoles mapping.
/// <list type="bullet">
///   <item>If MODULE_NAME is "Gateway" → removes ALL controllers (Gateway is YARP-only, no business endpoints)</item>
///   <item>If MODULE_NAME is set to a server role → keeps controllers allowed for that role under ServerRoles config</item>
///   <item>If MODULE_NAME is empty/not set (monolith) → keeps ALL controllers (no filtering)</item>
/// </list>
/// </summary>
public class ModuleControllerFeatureProvider : IApplicationFeatureProvider<ControllerFeature>
{
    private readonly string? _activeModule;
    private readonly IConfiguration _configuration;

    public ModuleControllerFeatureProvider(IConfiguration configuration)
    {
        _activeModule = Environment.GetEnvironmentVariable("MODULE_NAME");
        _configuration = configuration;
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

        // 1. Get the list of allowed controllers from ServerRoles configuration
        var allowedControllers = _configuration
            .GetSection($"Architecture:ServerRoles:{_activeModule}:Controllers")
            .GetChildren()
            .Select(c => c.Value!)
            .ToList();

        // 2. If the ServerRole is not configured, fall back to exact match on MODULE_NAME
        if (allowedControllers.Count == 0)
        {
            allowedControllers.Add(_activeModule);
        }

        var controllersToRemove = new List<TypeInfo>();

        foreach (var controller in feature.Controllers)
        {
            var moduleAttr = controller.GetCustomAttribute<BelongsToModuleAttribute>();

            // Remove controllers that don't have the attribute or belong to a different runtime module.
            if (
                moduleAttr == null
                || !allowedControllers.Contains(
                    moduleAttr.ModuleName,
                    StringComparer.OrdinalIgnoreCase
                )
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
