
using Core.Application;
using Compliance.Infrastructure;
using Entitlements.Infrastructure;
using Identity.Application;
using Identity.Infrastructure;
using Marketplace.Infrastructure;
using Plugins.Infrastructure;

namespace API.Extensions;

/// <summary>
/// Conditional module registration for monolith/microservice deployment modes.
///
/// MODULE_NAME env var controls which module loads:
///   - Not set / empty → Monolith: all modules load
///   - "Gateway"       → No modules (YARP proxy only)
///   - "Identity"      → Identity module only
///   - "Entitlements"  → Entitlements module only
///   - "Compliance"    → Compliance module only
///   - "Plugins"       → Plugins module only
///   - "Marketplace"   → Marketplace module only
///
/// IMPORTANT: The scripe CLI (new-module / remove-module) auto-wires this file.
/// The CLI pattern-matches on:
///   1. "using {Module}.Infrastructure;" imports at the top
///   2. "if (isMonolith || moduleName.Equals(...)" conditional blocks
///   3. "builder.Services.AddCoreApplication(" as the insertion anchor
/// Do NOT change these patterns without updating the CLI accordingly.
/// </summary>
public static class ModuleRegistration
{
    /// <summary>
    /// Registers active modules based on MODULE_NAME environment variable.
    /// </summary>
    public static void RegisterModules(this WebApplicationBuilder builder)
    {
        // ═══════════════════════════════════════════════════════════
        // Module Registration (conditional in microservice mode)
        // ═══════════════════════════════════════════════════════════
        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME") ?? "";
        var isMonolith = string.IsNullOrEmpty(moduleName);

        // Collect mediator assembly markers for active modules
        var mediatorAssemblies = new List<Type> { typeof(ModuleRegistration) };


        if (isMonolith || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(global::Identity.Application.DependencyInjection));
            builder.Services.AddIdentityModule(builder.Configuration, builder.Environment);
        }

        if (isMonolith || moduleName.Equals("Entitlements", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Entitlements.Application.DependencyInjection));
            mediatorAssemblies.Add(typeof(Entitlements.Infrastructure.DependencyInjection)); // Billing handlers live in Infrastructure (DbContext access)
            builder.Services.AddEntitlementsModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Compliance", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Compliance.Application.DependencyInjection));
            builder.Services.AddComplianceModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Plugins", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Plugins.Application.DependencyInjection));
            builder.Services.AddPluginsModule(builder.Configuration);
        }

        if (isMonolith || moduleName.Equals("Marketplace", StringComparison.OrdinalIgnoreCase))
        {
            mediatorAssemblies.Add(typeof(Marketplace.Application.DependencyInjection));
            builder.Services.AddMarketplaceModule(builder.Configuration);
        }

        // Register Core Application (mediator, behaviors, Domain Events, Caching)
        builder.Services.AddCoreApplication(builder.Configuration, mediatorAssemblies.ToArray());
    }
}
