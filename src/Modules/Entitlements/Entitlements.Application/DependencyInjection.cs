using System.Reflection;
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
        this IServiceCollection services,
        Core.Application.Abstractions.IWebhookEventRegistry? webhookRegistry = null)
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

        // Webhook event catalog — delegates to dedicated file (SRP)
        if (webhookRegistry is not null)
            WebhookEventCatalog.Register(webhookRegistry);

        return services;
    }

    /// <summary>
    /// Get assembly for MediatR registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
