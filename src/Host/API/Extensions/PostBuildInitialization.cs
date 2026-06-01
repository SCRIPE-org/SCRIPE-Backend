using Core.Application;
using Core.Application.Diagnostics;
using Microsoft.Extensions.Options;

namespace API.Extensions;

/// <summary>
/// Post-build initialization that runs after WebApplication.Build().
/// Initializes singletons that require the final DI container (not intermediate providers).
/// </summary>
public static class PostBuildInitialization
{
    /// <summary>
    /// Initializes webhook event catalogs and module registry after the DI container is finalized.
    /// </summary>
    public static void InitializePostBuild(this WebApplication app)
    {
        // ═══════════════════════════════════════════════════════════
        // Webhook event catalogs (auto-discovery via IWebhookEventCatalog)
        // Each module registers its catalog in DI; this loop discovers and invokes them all.
        // ═══════════════════════════════════════════════════════════
        app.Services.InitializeWebhookEventCatalogs();

        // Auto-register all modules in the ModuleRegistry
        var moduleRegistry =
            app.Services.GetRequiredService<Core.Infrastructure.Architecture.ModuleRegistry>();
        foreach (
            var registration in app.Services.GetServices<Core.Infrastructure.Architecture.IModuleRegistration>()
        )
        {
            registration.Register(moduleRegistry);
        }

        // ═══════════════════════════════════════════════════════════
        // AstraFlow Startup Diagnostics
        // Runs the full registration report (handlers, behaviors, mapping rules, findings).
        // Findings are logged at appropriate severity levels; errors abort startup by default.
        // Behavior governed by AstraFlow:Diagnostics in appsettings.json.
        // ═══════════════════════════════════════════════════════════
        var diagnosticsOptions = app.Services
            .GetRequiredService<IOptions<ScripeAstraFlowDiagnosticsOptions>>()
            .Value;

        AstraFlowStartupDiagnostics.RunAndLog(app.Services, diagnosticsOptions);
    }
}
