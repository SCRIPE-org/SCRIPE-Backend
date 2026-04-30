using System.Reflection;
using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Mapping;
using Entitlements.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace Entitlements.Application;

/// <summary>
/// Entitlements Application layer DI registration
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Add Entitlements Application services (for MediatR assembly scanning)
    /// </summary>
    public static IServiceCollection AddEntitlementsApplication(
        this IServiceCollection services)
    {
        // Register AutoMapper ID encryption resolvers
        services.AddTransient<FeatureIdResolver>();
        services.AddTransient<EditionIdResolver>();
        services.AddTransient<EditionTenantIdResolver>();
        services.AddTransient<EditionFeatureIdResolver>();
        services.AddTransient<EditionFeatureFeatureIdResolver>();
        services.AddTransient<SubscriptionIdResolver>();
        services.AddTransient<SubscriptionTenantIdResolver>();
        services.AddTransient<SubscriptionEditionIdResolver>();
        services.AddTransient<OverrideIdResolver>();
        services.AddTransient<OverrideTenantIdResolver>();
        services.AddTransient<OverrideFeatureIdResolver>();
        // Billing resolvers
        services.AddTransient<InvoiceIdResolver>();
        services.AddTransient<InvoiceTenantIdResolver>();
        services.AddTransient<InvoiceSubscriptionIdResolver>();
        services.AddTransient<InvoiceLineItemIdResolver>();
        services.AddTransient<TransactionIdResolver>();
        services.AddTransient<TransactionInvoiceIdResolver>();
        services.AddTransient<TransactionTenantIdResolver>();

        // AutoMapper profiles (v16+ API requires configuration delegate)
        services.AddAutoMapper(cfg => cfg.AddMaps(Assembly.GetExecutingAssembly()));

        // Application Services
        services.AddScoped<IEditionConstraintValidator, EditionConstraintValidator>();

        // Webhook Orchestrator — shared post-verification processing pipeline for all gateways
        // NOTE: Also registered in Infrastructure DI. This ensures it's available even in
        // application-layer tests that don't load the Infrastructure layer.
        // RegisterServices is idempotent — last-wins for scoped registrations.
        services.AddScoped<IWebhookOrchestrator, WebhookOrchestrator>();

        // Register webhook event catalog (auto-discovered post-build via IWebhookEventCatalog)
        services.AddSingleton<IWebhookEventCatalog, EntitlementsWebhookEventCatalog>();

        return services;
    }

    /// <summary>
    /// Get assembly for MediatR registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
