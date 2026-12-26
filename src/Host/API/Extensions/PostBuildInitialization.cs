using Core.Application;
using Core.Application.Abstractions;
using Core.Application.Diagnostics;
using Core.Application.Services;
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
        // Configure SecureIdEncryptResolver ambient service for convention mapping profiles
        // ═══════════════════════════════════════════════════════════
        var idEncryption = app.Services.GetService<IIdEncryptionService>();
        if (idEncryption is not null)
        {
            Core.Application.Mapping.Resolvers.SecureIdEncryptResolver.Configure(idEncryption);
        }

        // ═══════════════════════════════════════════════════════════
        // Webhook event catalogs (auto-discovery via IWebhookEventCatalog)
        // Each module registers its catalog in DI; this loop discovers and invokes them all.
        // ═══════════════════════════════════════════════════════════
        app.Services.InitializeWebhookEventCatalogs();

        // ═══════════════════════════════════════════════════════════
        // Entity-type catalogs (auto-discovery via IEntityTypeCatalog)
        // Populates the cross-module stable entity-type registry.
        // ═══════════════════════════════════════════════════════════
        app.Services.InitializeEntityTypeCatalogs();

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
        var diagnosticsOptions = app
            .Services.GetRequiredService<IOptions<ScripeAstraFlowDiagnosticsOptions>>()
            .Value;

        AstraFlowStartupDiagnostics.RunAndLog(app.Services, diagnosticsOptions);

        var startupLogger = app
            .Services.GetRequiredService<ILoggerFactory>()
            .CreateLogger("SCRIPE.Startup");

        // ═══════════════════════════════════════════════════════════
        // Entitlements & signup safety guards:
        // NoOpFeatureChecker makes ALL features appear enabled/unlimited;
        // NoOpPublicEditionProvider silently empties public signup editions.
        // Fail fast in Production; log critical outside Production.
        // ═══════════════════════════════════════════════════════════
        ValidateRequiredRuntimeProviders(
            app.Services,
            app.Environment,
            startupLogger,
            app.Configuration
        );

        using (var scope = app.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;

            var stripeSecret = app.Configuration["Stripe:WebhookSecret"];
            if (!string.IsNullOrWhiteSpace(stripeSecret))
            {
                var signupSessionRepo =
                    sp.GetService<Identity.Domain.Interfaces.ISignupSessionRepository>();
                if (signupSessionRepo is null)
                {
                    startupLogger.LogWarning(
                        "SIGNUP SAFETY: Stripe webhooks are enabled (Stripe:WebhookSecret is set) "
                            + "but ISignupSessionRepository is not registered. "
                            + "Stripe checkout.session.completed events will be published as "
                            + "SignupCheckoutCompletedEvent but no handler will activate the SignupSession. "
                            + "Load the Identity module to enable the full self-service signup flow."
                    );
                }
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Signup topology guard:
        // Self-service signup is supported in monolith and in composite Auth/Identity
        // server roles that load both Identity and Entitlements in the same process.
        // It is not a true distributed microservice flow yet: SignupCheckoutCompletedEvent
        // and SubscriptionChangedEvent still require in-process handlers until the event
        // bus is implemented with real cross-process delivery.
        var moduleName = Environment.GetEnvironmentVariable("MODULE_NAME");
        var signupEnabled = app.Configuration.GetValue<bool>("Signup:Enabled", true);
        if (signupEnabled && !string.IsNullOrWhiteSpace(moduleName))
        {
            var activeServices = app
                .Configuration.GetSection($"Architecture:ServerRoles:{moduleName}:Services")
                .GetChildren()
                .Select(s => s.Value)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Cast<string>()
                .ToList();

            if (
                activeServices.Count == 0
                && (
                    moduleName.Equals("Auth", StringComparison.OrdinalIgnoreCase)
                    || moduleName.Equals("Identity", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                activeServices.Add("Identity");
                activeServices.Add("Entitlements");
            }

            var hasSignupTopology =
                activeServices.Contains("Identity", StringComparer.OrdinalIgnoreCase)
                && activeServices.Contains("Entitlements", StringComparer.OrdinalIgnoreCase);

            if (!hasSignupTopology)
            {
                startupLogger.LogCritical(
                    "SIGNUP TOPOLOGY: Self-service signup requires monolith deployment or a composite "
                        + "Auth/Identity server role that loads both Identity and Entitlements in the same process. "
                        + "Current MODULE_NAME=\"{ModuleName}\". Public signup endpoints guarded by "
                        + "RequireSignupRuntimeAttribute return 503 in this topology. This is not a true "
                        + "distributed microservice signup flow until cross-process event delivery is implemented.",
                    moduleName
                );
            }
        }
    }

    /// <summary>
    /// Idempotently ensures all module database schemas exist in the target database.
    /// Runs on startup for both Monolith (Single-DB) and Microservice (Multi-DB) deployments.
    /// In Single-DB mode, creates dedicated schemas (identity, venue, analytics, etc.) in the single physical DB.
    /// In Multi-DB mode, creates the dedicated schema in each independent physical database.
    /// </summary>
    public static async Task InitializeDatabaseSchemasAsync(this WebApplication app)
    {
        var startupLogger = app
            .Services.GetRequiredService<ILoggerFactory>()
            .CreateLogger("SCRIPE.Startup.Database");

        using var scope = app.Services.CreateScope();
        var sp = scope.ServiceProvider;

        var registry = sp.GetService<Core.Infrastructure.Outbox.OutboxContextRegistry>();
        if (registry is null || registry.ContextTypes.Count == 0)
        {
            return;
        }

        var dbOptions = sp.GetService<
            IOptions<Core.Infrastructure.Database.DatabaseOptions>
        >()?.Value;
        var hasDedicatedMigrationConn =
            dbOptions is not null
            && !string.IsNullOrWhiteSpace(dbOptions.MigrationConnectionString)
            && !string.Equals(
                dbOptions.MigrationConnectionString,
                dbOptions.ConnectionString,
                StringComparison.Ordinal
            );

        if (hasDedicatedMigrationConn)
        {
            startupLogger.LogInformation(
                "Using Database:MigrationConnectionString for startup schema and outbox DDL initialization."
            );
        }

        startupLogger.LogDebug(
            "Found {Count} context types in OutboxContextRegistry.",
            registry.ContextTypes.Count
        );
        foreach (var contextType in registry.ContextTypes)
        {
            try
            {
                if (
                    sp.GetService(contextType)
                    is Core.Infrastructure.Database.BaseDbContext dbContext
                )
                {
                    await dbContext.EnsureSchemaCreatedAsync();
                    startupLogger.LogInformation(
                        "Ensured schema exists for {ContextType}",
                        contextType.Name
                    );
                }
            }
            catch (Exception ex)
                when (Core.Infrastructure.Database.BaseDbContext.IsLeastPrivilegeDdlDenied(ex))
            {
                startupLogger.LogInformation(
                    "Skipping startup schema DDL for {ContextType}: runtime connects with least-privilege RLS role without Database:MigrationConnectionString.",
                    contextType.Name
                );
            }
            catch (Exception ex)
            {
                startupLogger.LogWarning(
                    ex,
                    "Failed to ensure schema for {ContextType}. Startup will continue.",
                    contextType.Name
                );
            }
        }

        var outboxInitializer = sp.GetService<Core.Infrastructure.Outbox.OutboxTableInitializer>();
        if (outboxInitializer is not null)
        {
            try
            {
                await outboxInitializer.EnsureAllTablesAsync();
                startupLogger.LogInformation(
                    "Ensured outbox and inbox tables exist across all module schemas."
                );
            }
            catch (Exception ex)
                when (Core.Infrastructure.Database.BaseDbContext.IsLeastPrivilegeDdlDenied(ex))
            {
                startupLogger.LogInformation(
                    "Skipping startup outbox table DDL: runtime connects with least-privilege RLS role without Database:MigrationConnectionString."
                );
            }
            catch (Exception ex)
            {
                startupLogger.LogWarning(
                    ex,
                    "Failed to ensure outbox tables during startup database initialization."
                );
            }
        }

        BackgroundJobsConfiguration.EnsureHangfireSchemaIfConfigured(
            app.Configuration,
            startupLogger
        );
        startupLogger.LogDebug("Completed InitializeDatabaseSchemasAsync.");
        return;
    }

    /// <summary>
    /// Verifies that <see cref="IFeatureChecker"/> and (for roles hosting Entitlements or public
    /// signup) <see cref="IPublicEditionProvider"/> do not resolve to fail-open NoOp
    /// implementations. Always logs critical; throws in Production for required providers.
    /// </summary>
    public static void ValidateRequiredRuntimeProviders(
        IServiceProvider rootServices,
        IHostEnvironment environment,
        ILogger startupLogger,
        IConfiguration? configuration = null,
        string? moduleName = null
    )
    {
        var featureChecker = rootServices.GetService<IFeatureChecker>();
        if (featureChecker is NoOpFeatureChecker)
        {
            const string message =
                "ENTITLEMENTS SAFETY: IFeatureChecker is NoOpFeatureChecker. "
                + "All features appear ENABLED and all quotas are UNLIMITED for every tenant. "
                + "If the Entitlements module should be active, verify module loading, DB configuration, and DI registration. "
                + "This is a production risk — subscriptions will NOT be enforced.";

            startupLogger.LogCritical(message);
            if (environment.IsProduction())
            {
                throw new InvalidOperationException(message);
            }
        }

        using var scope = rootServices.CreateScope();
        var publicEditionProvider = scope.ServiceProvider.GetService<IPublicEditionProvider>();
        if (publicEditionProvider is NoOpPublicEditionProvider)
        {
            const string message =
                "SIGNUP SAFETY: IPublicEditionProvider is NoOpPublicEditionProvider. "
                + "The self-service signup flow (/api/signup/*) will return an empty editions list — "
                + "users cannot select a subscription plan and signup will silently fail. "
                + "Load the Entitlements module (MODULE_NAME=\"\" or MODULE_NAME=\"Entitlements\") "
                + "or register a custom IPublicEditionProvider implementation.";

            var effectiveModuleName =
                moduleName ?? Environment.GetEnvironmentVariable("MODULE_NAME");
            var isMonolith = string.IsNullOrWhiteSpace(effectiveModuleName);
            var signupEnabled = configuration?.GetValue<bool>("Signup:Enabled", true) ?? true;
            var configuredServices =
                configuration is null || isMonolith
                    ? []
                    : configuration
                        .GetSection($"Architecture:ServerRoles:{effectiveModuleName}:Services")
                        .GetChildren()
                        .Select(s => s.Value)
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .ToList();
            var hostsSignupOrEntitlements =
                isMonolith
                || effectiveModuleName!.Equals("Entitlements", StringComparison.OrdinalIgnoreCase)
                || configuredServices.Contains("Entitlements", StringComparer.OrdinalIgnoreCase)
                || (
                    signupEnabled
                    && (
                        effectiveModuleName.Equals("Auth", StringComparison.OrdinalIgnoreCase)
                        || effectiveModuleName.Equals(
                            "Identity",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                );

            startupLogger.LogCritical(message);
            if (environment.IsProduction() && hostsSignupOrEntitlements)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
