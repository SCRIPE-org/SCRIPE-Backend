
using Core.Application;
using Core.Application.Abstractions;
using Core.Application.Diagnostics;
using Core.Infrastructure.Features;
using Microsoft.Extensions.Logging;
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

        // ═══════════════════════════════════════════════════════════
        // Entitlements safety check: warn if NoOpFeatureChecker is active
        // NoOp makes ALL features appear enabled/unlimited — dangerous if
        // the Entitlements module is supposed to be loaded but failed silently.
        // ═══════════════════════════════════════════════════════════
        var featureChecker = app.Services.GetService<IFeatureChecker>();
        if (featureChecker is NoOpFeatureChecker)
        {
            var startupLogger = app.Services
                .GetRequiredService<ILoggerFactory>()
                .CreateLogger("SCRIPE.Startup");

            startupLogger.LogCritical(
                "ENTITLEMENTS SAFETY: IFeatureChecker is NoOpFeatureChecker. " +
                "All features appear ENABLED and all quotas are UNLIMITED for every tenant. " +
                "If the Entitlements module should be active, verify module loading, DB configuration, and DI registration. " +
                "This is a production risk — subscriptions will NOT be enforced."
            );
        }
    }
}
