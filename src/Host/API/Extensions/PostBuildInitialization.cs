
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

        var startupLogger = app.Services
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("SCRIPE.Startup");

        // ═══════════════════════════════════════════════════════════
        // Entitlements safety check: warn if NoOpFeatureChecker is active
        // NoOp makes ALL features appear enabled/unlimited — dangerous if
        // the Entitlements module is supposed to be loaded but failed silently.
        // ═══════════════════════════════════════════════════════════
        var featureChecker = app.Services.GetService<IFeatureChecker>();
        if (featureChecker is NoOpFeatureChecker)
        {
            startupLogger.LogCritical(
                "ENTITLEMENTS SAFETY: IFeatureChecker is NoOpFeatureChecker. " +
                "All features appear ENABLED and all quotas are UNLIMITED for every tenant. " +
                "If the Entitlements module should be active, verify module loading, DB configuration, and DI registration. " +
                "This is a production risk — subscriptions will NOT be enforced."
            );
        }

        // ═══════════════════════════════════════════════════════════
        // Self-service signup guard (§3.10):
        // The signup flow (RegisterTenantSelfServiceCommand + SelfServiceSignupController)
        // calls IPublicEditionProvider to resolve which editions the user can select.
        //
        // ═══════════════════════════════════════════════════════════
        // Scoped-service advisory checks:
        // Both IPublicEditionProvider and ISignupSessionRepository are registered
        // as *scoped* services, so they MUST be resolved from a temporary scope —
        // resolving from the root provider throws InvalidOperationException.
        // ═══════════════════════════════════════════════════════════
        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;

            var publicEditionProvider = sp.GetService<IPublicEditionProvider>();
            if (publicEditionProvider is NoOpPublicEditionProvider)
            {
                startupLogger.LogCritical(
                    "SIGNUP SAFETY: IPublicEditionProvider is NoOpPublicEditionProvider. " +
                    "The self-service signup flow (/api/signup/*) will return an empty editions list — " +
                    "users cannot select a subscription plan and signup will silently fail. " +
                    "Load the Entitlements module (MODULE_NAME=\"\" or MODULE_NAME=\"Entitlements\") " +
                    "or register a custom IPublicEditionProvider implementation."
                );
            }

            var stripeSecret = app.Configuration["Stripe:WebhookSecret"];
            if (!string.IsNullOrWhiteSpace(stripeSecret))
            {
                var signupSessionRepo = sp.GetService<Identity.Domain.Interfaces.ISignupSessionRepository>();
                if (signupSessionRepo is null)
                {
                    startupLogger.LogWarning(
                        "SIGNUP SAFETY: Stripe webhooks are enabled (Stripe:WebhookSecret is set) " +
                        "but ISignupSessionRepository is not registered. " +
                        "Stripe checkout.session.completed events will be published as " +
                        "SignupCheckoutCompletedEvent but no handler will activate the SignupSession. " +
                        "Load the Identity module to enable the full self-service signup flow."
                    );
                }
            }
        }


        // ═══════════════════════════════════════════════════════════
        // G15 monolith guard (HARD STOP):
        // The self-service signup saga depends on in-process cross-module events
        // (SignupCheckoutCompletedEvent: Entitlements → Identity; SubscriptionChangedEvent
        // for permission sync). In single-module (microservice) deployment those events
        // are silently LOST — paid tenants would never activate and would have zero
        // permissions. Refuse to start rather than corrupt signups.
        // v2 fix path: outbox + message bus at this exact event seam.
        // ═══════════════════════════════════════════════════════════
        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME");
        var signupEnabled = app.Configuration.GetValue<bool>("Signup:Enabled", true);
        if (signupEnabled &&
            !string.IsNullOrWhiteSpace(moduleName) &&
            !moduleName.Equals("Gateway", StringComparison.OrdinalIgnoreCase))
        {
            startupLogger.LogCritical(
                "SIGNUP TOPOLOGY: Self-service signup requires monolith deployment until the " +
                "SignupCheckoutCompletedEvent and SubscriptionChangedEvent seams are distributed. " +
                "Current MODULE_NAME=\"{ModuleName}\". The service will start, but public signup " +
                "endpoints return 503. Set Signup:Enabled=false for module services or run signup " +
                "in monolith mode (MODULE_NAME=\"\").",
                moduleName);
        }
    }
}
