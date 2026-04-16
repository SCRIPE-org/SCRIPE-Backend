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

        // ═══ Webhook Event Registration ═══
        if (webhookRegistry is not null)
        {
            // Subscription lifecycle
            webhookRegistry.Register("subscription.created", "Billing", "New subscription created");
            webhookRegistry.Register("subscription.activated", "Billing", "Subscription activated");
            webhookRegistry.Register("subscription.cancelled", "Billing", "Subscription cancelled");
            webhookRegistry.Register("subscription.expired", "Billing", "Subscription expired");
            webhookRegistry.Register("subscription.renewed", "Billing", "Subscription renewed");
            webhookRegistry.Register("subscription.upgraded", "Billing", "Subscription plan upgraded");
            webhookRegistry.Register("subscription.downgraded", "Billing", "Subscription plan downgraded");
            webhookRegistry.Register("subscription.trial_ending", "Billing", "Trial period ending soon");
            // Invoice lifecycle
            webhookRegistry.Register("invoice.created", "Billing", "New invoice generated");
            webhookRegistry.Register("invoice.paid", "Billing", "Invoice payment received");
            webhookRegistry.Register("invoice.overdue", "Billing", "Invoice past due date");
            webhookRegistry.Register("invoice.voided", "Billing", "Invoice voided");
            // Payment & Refund
            webhookRegistry.Register("payment.succeeded", "Billing", "Payment processed successfully");
            webhookRegistry.Register("payment.failed", "Billing", "Payment processing failed");
            webhookRegistry.Register("refund.created", "Billing", "Refund initiated");
        }

        return services;
    }

    /// <summary>
    /// Get assembly for MediatR registration
    /// </summary>
    public static Assembly GetAssembly() => typeof(DependencyInjection).Assembly;
}
