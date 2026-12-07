using System.Reflection;
using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Subscriptions.AssignEdition;
using Entitlements.Application.Commands.Subscriptions.AssignEditionSelfService;
using Entitlements.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Entitlements.Application;

/// <summary>
/// Entitlements Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Entitlements Application services (for mediator assembly scanning)
    /// </summary>
    public static IServiceCollection AddEntitlementsApplication(this IServiceCollection services)
    {
        // NOTE: EntitlementsMappingRule is auto-discovered by AddAstraFlowMapper via assembly scanning.
        // Do NOT register it manually here — that causes a duplicate-pair startup error.

        // Application Services
        services.AddScoped<IEditionConstraintValidator, EditionConstraintValidator>();
        services.AddScoped<
            IDirectSignupCheckoutRecoveryService,
            DirectSignupCheckoutRecoveryService
        >();
        services.AddScoped<IStripeWebhookHelper, StripeWebhookHelper>();
        services.AddScoped<IStripeWebhookEventProcessor, StripeWebhookEventProcessor>();

        // Required for AssignEditionSelfServiceCommandHandler composition pattern
        services.AddScoped<AssignEditionCommandHandler>();

        // Explicit Platform-Admin RLS elevation pipeline behavior for StrictTenant Entitlements CRUD
        services.AddTransient(
            typeof(AstraFlow.Mediator.IPipelineBehavior<,>),
            typeof(Entitlements.Application.Behaviors.PlatformEntitlementsRlsElevationBehavior<,>)
        );

        // Webhook Orchestrator — shared post-verification processing pipeline for all gateways
        // NOTE: Also registered in Infrastructure DI. This ensures it's available even in
        // application-layer tests that don't load the Infrastructure layer.
        // RegisterServices is idempotent — last-wins for scoped registrations.
        services.AddScoped<IWebhookOrchestrator, WebhookOrchestrator>();

        // Register webhook event catalog (auto-discovered post-build via IWebhookEventCatalog)
        services.AddSingleton<IWebhookEventCatalog, EntitlementsWebhookEventCatalog>();

        // ── Entity-Type Registry (cross-module entity-type catalog) ────────────
        services.AddSingleton<IEntityTypeCatalog, EntitlementsEntityTypeCatalog>();
        services.AddScoped<IEntityExistenceChecker, EntitlementsEntityExistenceChecker>();

        return services;
    }

    /// <summary>
    /// Get assembly for mediator registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
